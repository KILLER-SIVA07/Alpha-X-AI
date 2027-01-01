-- Parameterized transaction fragment, not a complete authorization procedure.
-- In the SAME transaction first set the verified owner, lock owner/session/grant/review,
-- check disabled, paused, expiry and current scopes, and run AccessPolicy.MayConsume.
-- $1 owner, $2 session, $3 grant, $4 revision, $5 review, $6 action,
-- $7 recomputed snapshot digest, $8 stable idempotency key. All IDs from trusted context.
WITH accepted AS (
    UPDATE alpha.reviews
    SET consumed_at=clock_timestamp()
    WHERE owner_id=$1 AND session_id=$2 AND grant_id=$3 AND grant_revision=$4
      AND review_id=$5 AND operation=$6 AND digest=$7
      AND cancelled_at IS NULL AND consumed_at IS NULL
      AND created_at<=clock_timestamp() AND expires_at>clock_timestamp()
    RETURNING owner_id,review_id
)
INSERT INTO alpha.outbox(owner_id,review_id,operation_key,state,changed_at)
SELECT owner_id,review_id,$8,'queued',clock_timestamp() FROM accepted
RETURNING review_id;
-- Commit only with exactly one returned row. Roll back on conflicts, failure or zero rows.
-- No external request before commit. Never requeue an unknown outcome automatically.
