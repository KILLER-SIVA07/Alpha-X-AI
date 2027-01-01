-- Review-only PostgreSQL starting migration. New empty database only.
-- Run as a separate migration owner. No role, password, grants or seed data here.
BEGIN;
CREATE SCHEMA alpha;
REVOKE ALL ON SCHEMA alpha FROM PUBLIC;
CREATE TABLE alpha.owners (
    owner_id uuid PRIMARY KEY,
    issuer text NOT NULL,
    subject text NOT NULL,
    disabled boolean NOT NULL DEFAULT true,
    paused boolean NOT NULL DEFAULT true,
    UNIQUE(issuer,subject)
);
CREATE TABLE alpha.sessions (
    owner_id uuid REFERENCES alpha.owners NOT NULL,
    session_id uuid NOT NULL,
    issued_at timestamptz NOT NULL,
    last_active timestamptz NOT NULL,
    step_up_at timestamptz,
    revoked_at timestamptz,
    PRIMARY KEY(owner_id,session_id),
    CHECK (last_active >= issued_at)
);
CREATE TABLE alpha.grants (
    owner_id uuid REFERENCES alpha.owners NOT NULL,
    grant_id uuid NOT NULL,
    service text NOT NULL CHECK(service IN ('gmail','linkedin','calendar')),
    subject_ref bytea NOT NULL,
    revision bigint NOT NULL CHECK(revision>0),
    encrypted_payload bytea NOT NULL,
    key_version text NOT NULL,
    expires_at timestamptz NOT NULL,
    revoked_at timestamptz,
    PRIMARY KEY(owner_id,grant_id),
    UNIQUE(owner_id,service,subject_ref)
);
CREATE UNIQUE INDEX single_active_member ON alpha.grants(owner_id)
    WHERE service='linkedin' AND revoked_at IS NULL;
CREATE TABLE alpha.records (
    owner_id uuid REFERENCES alpha.owners NOT NULL,
    record_id uuid NOT NULL,
    grant_id uuid,
    kind text NOT NULL CHECK(kind IN ('calendar','draft','attachment')),
    revision bigint NOT NULL CHECK(revision>0),
    encrypted_payload bytea NOT NULL,
    key_version text NOT NULL,
    PRIMARY KEY(owner_id,record_id),
    FOREIGN KEY(owner_id,grant_id) REFERENCES alpha.grants(owner_id,grant_id)
);
CREATE TABLE alpha.reviews (
    owner_id uuid NOT NULL,
    session_id uuid NOT NULL,
    grant_id uuid NOT NULL,
    grant_revision bigint NOT NULL CHECK(grant_revision>0),
    review_id uuid NOT NULL,
    operation text NOT NULL CHECK(operation IN ('send','trash','restore','publish')),
    digest bytea NOT NULL CHECK(octet_length(digest)=32),
    encrypted_snapshot bytea NOT NULL,
    key_version text NOT NULL,
    created_at timestamptz NOT NULL,
    expires_at timestamptz NOT NULL,
    consumed_at timestamptz,
    cancelled_at timestamptz,
    PRIMARY KEY(owner_id,review_id),
    FOREIGN KEY(owner_id,session_id) REFERENCES alpha.sessions(owner_id,session_id),
    FOREIGN KEY(owner_id,grant_id) REFERENCES alpha.grants(owner_id,grant_id),
    CHECK(expires_at>created_at AND expires_at<=created_at+interval '2 minutes'),
    CHECK(consumed_at IS NULL OR cancelled_at IS NULL)
);
CREATE TABLE alpha.outbox (
    owner_id uuid NOT NULL,
    review_id uuid NOT NULL,
    operation_key bytea NOT NULL CHECK(octet_length(operation_key)=32),
    state text NOT NULL CHECK(state IN ('queued','claimed','accepted','unknown','cancelled','rejected')),
    changed_at timestamptz NOT NULL,
    PRIMARY KEY(owner_id,review_id),
    UNIQUE(owner_id,operation_key),
    FOREIGN KEY(owner_id,review_id) REFERENCES alpha.reviews(owner_id,review_id)
);
-- Set alpha.owner_id transaction-locally from the authenticated principal.
-- A missing or reset setting grants no rows. Never expose SQL to clients.
DO $policies$
DECLARE relation_name text;
BEGIN
    FOREACH relation_name IN ARRAY ARRAY['owners','sessions','grants','records','reviews','outbox'] LOOP
        EXECUTE format('ALTER TABLE alpha.%I ENABLE ROW LEVEL SECURITY', relation_name);
        EXECUTE format('ALTER TABLE alpha.%I FORCE ROW LEVEL SECURITY', relation_name);
        EXECUTE format($policy$
            CREATE POLICY same_owner ON alpha.%I
            USING (owner_id = NULLIF(current_setting('alpha.owner_id',true),'')::uuid)
            WITH CHECK (owner_id = NULLIF(current_setting('alpha.owner_id',true),'')::uuid)
        $policy$, relation_name);
    END LOOP;
END;
$policies$;
COMMIT;
