-- Separate from the PostgreSQL design. Apply only to a new, approved D1 database.
PRAGMA foreign_keys=ON;

CREATE TABLE owners (
  id TEXT PRIMARY KEY,
  issuer TEXT NOT NULL,
  subject TEXT NOT NULL,
  enabled INTEGER NOT NULL DEFAULT 0 CHECK(enabled IN (0,1)),
  paused INTEGER NOT NULL DEFAULT 1 CHECK(paused IN (0,1)),
  UNIQUE(issuer, subject)
);
CREATE TABLE sessions (
  owner_id TEXT NOT NULL REFERENCES owners(id),
  id TEXT NOT NULL,
  token_digest TEXT NOT NULL UNIQUE,
  expires_at INTEGER NOT NULL,
  revoked_at INTEGER,
  PRIMARY KEY(owner_id,id)
);
CREATE TABLE grants (
  owner_id TEXT NOT NULL REFERENCES owners(id),
  id TEXT NOT NULL,
  service TEXT NOT NULL CHECK(service IN ('gmail','linkedin','calendar')),
  account_ref TEXT NOT NULL,
  version INTEGER NOT NULL CHECK(version>0),
  encrypted_token BLOB NOT NULL,
  key_version TEXT NOT NULL,
  revoked_at INTEGER,
  PRIMARY KEY(owner_id,id),
  UNIQUE(owner_id,service,account_ref)
);
CREATE UNIQUE INDEX one_linkedin_member ON grants(owner_id)
  WHERE service='linkedin' AND revoked_at IS NULL;
CREATE TABLE reviews (
  owner_id TEXT NOT NULL,
  id TEXT NOT NULL,
  session_id TEXT NOT NULL,
  grant_id TEXT NOT NULL,
  grant_version INTEGER NOT NULL,
  operation TEXT NOT NULL CHECK(operation IN ('mail.send','mail.trash','mail.spam','mail.restore','calendar.change','linkedin.publish')),
  payload_digest TEXT NOT NULL,
  encrypted_snapshot BLOB NOT NULL,
  key_version TEXT NOT NULL,
  expires_at INTEGER NOT NULL,
  canceled_at INTEGER,
  PRIMARY KEY(owner_id,id),
  FOREIGN KEY(owner_id,session_id) REFERENCES sessions(owner_id,id),
  FOREIGN KEY(owner_id,grant_id) REFERENCES grants(owner_id,id)
);
CREATE TABLE outbox (
  owner_id TEXT NOT NULL,
  review_id TEXT NOT NULL,
  session_id TEXT NOT NULL,
  grant_id TEXT NOT NULL,
  grant_version INTEGER NOT NULL,
  operation TEXT NOT NULL,
  payload_digest TEXT NOT NULL,
  operation_key TEXT NOT NULL,
  state TEXT NOT NULL DEFAULT 'queued' CHECK(state IN ('queued','claimed','accepted','rejected','unknown','canceled')),
  created_at INTEGER NOT NULL DEFAULT (unixepoch()),
  PRIMARY KEY(owner_id,review_id),
  UNIQUE(owner_id,operation_key),
  FOREIGN KEY(owner_id,review_id) REFERENCES reviews(owner_id,id)
);

-- An outbox insert is the single-use consumption. Runtime must derive owner and
-- session from the verified cookie and validate scopes, step-up, operation key
-- and decrypted snapshot before issuing the parameterized insert.
CREATE TRIGGER eligible_outbox BEFORE INSERT ON outbox
WHEN NEW.state <> 'queued' OR NOT EXISTS (
  SELECT 1 FROM reviews r
  JOIN owners o ON o.id=r.owner_id
  JOIN sessions s ON s.owner_id=r.owner_id AND s.id=r.session_id
  JOIN grants g ON g.owner_id=r.owner_id AND g.id=r.grant_id
  WHERE r.owner_id=NEW.owner_id AND r.id=NEW.review_id
    AND r.session_id=NEW.session_id AND r.grant_id=NEW.grant_id
    AND r.operation=NEW.operation AND r.payload_digest=NEW.payload_digest
    AND r.grant_version=NEW.grant_version AND g.version=NEW.grant_version
    AND o.enabled=1 AND s.revoked_at IS NULL AND g.revoked_at IS NULL
    AND r.canceled_at IS NULL AND r.expires_at>unixepoch() AND s.expires_at>unixepoch()
    AND ((g.service='gmail' AND r.operation LIKE 'mail.%')
      OR (g.service='calendar' AND r.operation='calendar.change')
      OR (g.service='linkedin' AND r.operation='linkedin.publish'))
)
BEGIN
  SELECT RAISE(ABORT,'approval unavailable');
END;

CREATE TABLE schedules (
  owner_id TEXT NOT NULL REFERENCES owners(id),
  id TEXT NOT NULL,
  grant_id TEXT,
  kind TEXT NOT NULL CHECK(kind IN ('gmail_inbox','linkedin_status','daily_news','calendar_reminder')),
  enabled INTEGER NOT NULL DEFAULT 0 CHECK(enabled IN (0,1)),
  next_at INTEGER NOT NULL,
  lease_until INTEGER,
  cursor TEXT,
  PRIMARY KEY(owner_id,id),
  FOREIGN KEY(owner_id,grant_id) REFERENCES grants(owner_id,id)
);
CREATE INDEX schedules_due ON schedules(enabled,next_at);
CREATE TABLE delivery_keys (
  owner_id TEXT NOT NULL,
  schedule_id TEXT NOT NULL,
  item_key TEXT NOT NULL,
  PRIMARY KEY(owner_id,schedule_id,item_key),
  FOREIGN KEY(owner_id,schedule_id) REFERENCES schedules(owner_id,id)
);
