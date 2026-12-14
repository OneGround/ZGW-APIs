-- Backfill of enkelvoudiginformatieobjectversies.informatieobjecttype
-- ---------------------------------------------------------------------------------------------------------------------
-- The informatieobjecttype moved from the document (enkelvoudiginformatieobjecten) to every version of that document
-- (enkelvoudiginformatieobjectversies). The EF migration "move_informatieobjecttype_to_versie" only changes the structure:
-- the column on the document is renamed to latest_informatieobjecttype and the new column on the versions is empty (NULL).
-- This script fills that column for the versions that existed before: every version gets the type of its document
-- (without trailing slash). Before the move the type of a document could not change, so this is the type of all its versions.
--
-- Why a script and not part of the EF migration: a migration runs in one transaction while the service starts. Updating a very large
-- versions table in one transaction takes long and holds locks. This script commits per batch instead.
--
-- Usage
--   * Run it AFTER the EF migration has been applied. Until the backfill has run, the API falls back to the type of the document for
--     versions without a type, and when the type of a document changes it first gives the versions without a type the previous type,
--     so history is kept. The backfill is needed to make the column on the versions complete (and so to remove that fallback).
--   * Run it on a connection WITHOUT an open transaction (psql autocommit, or pgAdmin/DBeaver in auto-commit mode).
--     The DO block commits per batch, which PostgreSQL only allows outside a transaction block (PostgreSQL 11 or newer).
--   * It is safe to run again, also after an interruption: versions that already have a type are never overwritten.
--   * Versions whose document has no type stay NULL (see the check below).
--   * The audit columns (modificationtime, modifiedby) of the versions are NOT changed: this is a technical backfill, not a user edit.
--   * Optional: stop API instances that still run the old version first, otherwise they can keep inserting versions without a type.
--     The script does a single pass. Run it (and the check below) once more afterwards to pick up versions that were inserted while it ran.
--
-- Check before and after (the result must be 0 after the backfill, and when it is, the column may be made NOT NULL):
--   SELECT count(*) FROM enkelvoudiginformatieobjectversies WHERE informatieobjecttype IS NULL;
-- ---------------------------------------------------------------------------------------------------------------------

DO
$backfill$
DECLARE
    c_batch_size      CONSTANT integer := 5000;     -- rows per batch (and per commit)
    v_last_id         uuid := '00000000-0000-0000-0000-000000000000';
    v_total           bigint;
    v_updated         bigint;
    v_batch_last_id   uuid;
    v_total_updated   bigint := 0;
BEGIN
    LOOP
        -- One batch: the next versions without a type (ordered by id, so a version that can not be filled is not read again)
        WITH batch AS (
            SELECT v.id, v.enkelvoudiginformatieobject_id AS eio_id
            FROM enkelvoudiginformatieobjectversies v
            WHERE v.informatieobjecttype IS NULL AND v.id > v_last_id
            ORDER BY v.id
            LIMIT c_batch_size
        ),
        updated AS (
            UPDATE enkelvoudiginformatieobjectversies v
            SET informatieobjecttype = rtrim(e.latest_informatieobjecttype, '/')
            FROM batch b
            JOIN enkelvoudiginformatieobjecten e ON e.id = b.eio_id
            WHERE v.id = b.id
              AND v.informatieobjecttype IS NULL
              AND rtrim(coalesce(e.latest_informatieobjecttype, ''), '/') <> ''
            RETURNING v.id
        )
        SELECT (SELECT count(*) FROM batch),
               (SELECT count(*) FROM updated),
               (SELECT b.id FROM batch b ORDER BY b.id DESC LIMIT 1)
        INTO v_total, v_updated, v_batch_last_id;

        EXIT WHEN v_total = 0;

        v_last_id := v_batch_last_id;
        v_total_updated := v_total_updated + v_updated;
        RAISE NOTICE 'Batch of % versions: % filled (total filled: %)', v_total, v_updated, v_total_updated;

        COMMIT;
    END LOOP;

    RAISE NOTICE 'Done: % versions filled. Versions that are left alone have a document without informatieobjecttype.', v_total_updated;
END
$backfill$;
