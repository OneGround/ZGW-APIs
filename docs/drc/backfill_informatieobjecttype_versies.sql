-- Backfill of enkelvoudiginformatieobjectversies.informatieobjecttype
-- ---------------------------------------------------------------------------------------------------------------------
-- The informatieobjecttype moved from the document (enkelvoudiginformatieobjecten) to every version of that document
-- (enkelvoudiginformatieobjectversies). The EF migration "move_informatieobjecttype_to_versie" only changes the structure:
-- the column on the document is renamed to latest_informatieobjecttype and the new column on the versions is empty (NULL).
-- This script fills that column for the versions that existed before: every version gets the type of its document
-- (without trailing slash). Before the move the type of a document could not change, so this is the type of all its versions.
--
-- Why a script and not part of the EF migration: a migration runs in one transaction while the service starts. Updating a very large
-- versions table in one transaction takes long and holds locks. This script commits per row instead (see "How it works").
--
-- Usage
--   * Run it AFTER the EF migration has been applied. Until the backfill has run, the API falls back to the type of the document for
--     versions without a type, and when the type of a document changes it first gives the versions without a type the previous type,
--     so history is kept. The backfill is needed to make the column on the versions complete (and so to remove that fallback).
--   * Needs PostgreSQL 11 or newer (the DO block commits while it runs), and a role that may update the table.
--   * IMPORTANT: the DO block must NOT run inside a transaction, otherwise it stops at once with
--       ERROR:  invalid transaction termination   (SQL state 2D000, "at COMMIT")
--     That happens when the client wraps what it sends in a transaction: a client in manual-commit mode, an explicit BEGIN,
--     or a client that sends the whole editor text as ONE query string (then the statements share an implicit transaction).
--     What works: psql -f <this file>  (or psql with this file piped in), or, in a GUI client, auto-commit mode and execute the
--     statements one by one: first the SET statements, then ONLY the DO block (select it and run the selection).
--     Nothing has been changed when you get this error; just run it again the right way.
--   * It is safe to run again, also after an interruption: versions that already have a type are never overwritten.
--   * Versions whose document has no type stay NULL (see the check below).
--   * The audit columns (modificationtime, modifiedby) of the versions are NOT changed: this is a technical backfill, not a user edit.
--   * Optional: stop API instances that still run the old version first, otherwise they can keep inserting versions without a type.
--     The script does a single pass over the table. Run it (and the check below) once more afterwards to pick up versions that
--     were inserted while it ran.
--   * Progress is reported as NOTICE messages, including the WAL written so far (for the whole cluster, so including other traffic)
--     and the WAL per filled version. Use a trial run first (backfill.max_rows) to see what the full run will cost: compare the
--     bytes per filled version with about 8 kB (one page image per row; the script is meant to stay far below that) and check
--     pg_stat_user_tables.n_tup_hot_upd for the table. The audit trail of other work is not affected.
--   * It keeps waiting while a replication slot that is in use, or a standby, is behind by more than backfill.max_slot_lag_mb.
--     Stop it (Ctrl+C) and resume with backfill.start_block when the consumer does not catch up.
--
-- Settings (set them in the same session, before the DO block)
--   backfill.start_block       Block number to start at (default 0). The progress messages print the block to resume at.
--   backfill.max_rows          Stop after this many filled versions (default 0 = no limit): use it for a trial run.
--   backfill.max_slot_lag_mb   Pause while a replication slot retains more WAL than this, or a standby is further behind
--                              (default 2048, 0 = off). Protects pg_wal and consumers of the WAL (logical replication, standbys).
--                              Needs a role that can see pg_stat_replication (superuser or pg_monitor); otherwise only the slots count.
--
-- How it works (and why)
--   The table is processed in physical order (by block), and every version is committed on its own. That matters for the WAL:
--     * The ids are random UUIDs. Processing in id order touches a different page for almost every row, and after a checkpoint
--       the first change to a page writes the whole 8 kB page to the WAL. Processing in physical order touches every page once.
--     * Committing per row lets PostgreSQL reuse the space of the previous row version on the same page (a HOT update), which
--       avoids new entries in every index and avoids doubling the table. Committing per batch does not allow that. How much this
--       saves depends on free space in the pages and on old row versions being cleaned up in time (fillfactor, a vacuum horizon that
--       is held back by long transactions or by hot_standby_feedback), so do a trial run first (see below).
--     * Every commit is short, so no locks are held for long and no long transaction holds back vacuum.
--   A block range is read with a list of tuple ids (ctid = ANY(array)), which is a Tid Scan on all supported PostgreSQL versions.
--
-- After the backfill
--   * Autovacuum has to clean up the old row versions (the table can temporarily grow). Check it keeps up, or run a VACUUM.
--   * Check (the result must be 0, and when it is the column may be made NOT NULL, see the follow-up change):
--       SELECT count(*) FROM enkelvoudiginformatieobjectversies WHERE informatieobjecttype IS NULL;
-- ---------------------------------------------------------------------------------------------------------------------

SET statement_timeout = 0;      -- the whole DO block counts as one statement, even with the commits
SET synchronous_commit = off;   -- no wait for a WAL flush per commit; a crash can lose the last rows, which are filled by running it again
-- SET backfill.start_block = '0';
-- SET backfill.max_rows = '0';
-- SET backfill.max_slot_lag_mb = '2048';

DO
$backfill$
DECLARE
    c_blocks_per_range CONSTANT bigint  := 250;   -- blocks that are read at once (about 5000 versions)
    c_max_offset       CONSTANT integer := 291;   -- maximum number of rows in a block (MaxHeapTuplesPerPage for 8 kB blocks)
    c_report_ranges    CONSTANT bigint  := 20;    -- report progress every this many block ranges
    c_pause_seconds    CONSTANT integer := 10;

    v_start_block      bigint := coalesce(nullif(current_setting('backfill.start_block', true), '')::bigint, 0);
    v_max_rows         bigint := coalesce(nullif(current_setting('backfill.max_rows', true), '')::bigint, 0);
    v_max_slot_lag_mb  bigint := coalesce(nullif(current_setting('backfill.max_slot_lag_mb', true), '')::bigint, 2048);

    v_lsn_start        pg_lsn := pg_current_wal_lsn();
    v_block            bigint := v_start_block;
    v_range_start      bigint;
    v_total_blocks     bigint;
    v_ranges           bigint := 0;
    v_filled           bigint := 0;
    v_left_alone       bigint := 0;
    v_row_count        bigint;
    v_lag_mb           numeric;
    v_lag_source       text;
    v_wal_bytes        numeric;
    v_stopped          boolean := false;
    r                  record;
BEGIN
    -- The size at the start. Pages added while the script runs hold new row versions (which already have a type) and versions that old API
    -- instances insert: those are picked up by running the script once more afterwards.
    v_total_blocks := pg_relation_size('enkelvoudiginformatieobjectversies') / current_setting('block_size')::bigint;

    LOOP
        EXIT WHEN v_block >= v_total_blocks;

        -- Wait while the WAL piles up on a slot or a standby
        LOOP
            EXIT WHEN v_max_slot_lag_mb = 0;

            SELECT x.lag_bytes / 1048576.0, x.source
            INTO v_lag_mb, v_lag_source
            FROM (
                -- Slots that are not in use are left out: they can not catch up, so waiting for them does not help
                SELECT pg_wal_lsn_diff(pg_current_wal_lsn(), restart_lsn) AS lag_bytes, 'slot ' || slot_name AS source
                FROM pg_replication_slots WHERE restart_lsn IS NOT NULL AND active
                UNION ALL
                SELECT pg_wal_lsn_diff(pg_current_wal_lsn(), replay_lsn), 'standby ' || coalesce(application_name, '')
                FROM pg_stat_replication WHERE replay_lsn IS NOT NULL
            ) x
            ORDER BY x.lag_bytes DESC
            LIMIT 1;

            EXIT WHEN coalesce(v_lag_mb, 0) <= v_max_slot_lag_mb;

            COMMIT; -- do not hold a snapshot while waiting
            RAISE NOTICE 'Paused at block %: % retains % MB of WAL (limit % MB). Waiting % seconds...',
                v_block, v_lag_source, round(v_lag_mb), v_max_slot_lag_mb, c_pause_seconds;
            PERFORM pg_sleep(c_pause_seconds);
        END LOOP;

        v_range_start := v_block;

        -- The versions without a type in this block range, in physical order
        FOR r IN
            SELECT v.id, v.enkelvoudiginformatieobject_id AS eio_id
            FROM enkelvoudiginformatieobjectversies v
            WHERE v.ctid = ANY (ARRAY(
                      SELECT format('(%s,%s)', b, o)::tid
                      FROM generate_series(v_range_start, v_range_start + c_blocks_per_range - 1) b, generate_series(1, c_max_offset) o))
              AND v.informatieobjecttype IS NULL
            ORDER BY v.ctid
        LOOP
            UPDATE enkelvoudiginformatieobjectversies v
            SET informatieobjecttype = rtrim(e.latest_informatieobjecttype, '/')
            FROM enkelvoudiginformatieobjecten e
            WHERE v.id = r.id
              AND e.id = r.eio_id
              AND v.informatieobjecttype IS NULL
              AND rtrim(coalesce(e.latest_informatieobjecttype, ''), '/') <> '';

            GET DIAGNOSTICS v_row_count = ROW_COUNT;
            IF v_row_count = 0 THEN
                v_left_alone := v_left_alone + 1; -- the document has no type (or the version was filled in the meantime)
            ELSE
                v_filled := v_filled + 1;
            END IF;

            COMMIT; -- one version per transaction: see "How it works"

            IF v_max_rows > 0 AND v_filled >= v_max_rows THEN
                v_stopped := true;
                EXIT;
            END IF;
        END LOOP;

        EXIT WHEN v_stopped;

        v_block := v_range_start + c_blocks_per_range;
        v_ranges := v_ranges + 1;

        IF v_ranges % c_report_ranges = 0 THEN
            v_wal_bytes := pg_wal_lsn_diff(pg_current_wal_lsn(), v_lsn_start);
            RAISE NOTICE 'Block % of %: % versions filled, % left alone, WAL written % (% bytes per filled version). Resume with backfill.start_block = %',
                v_block, v_total_blocks, v_filled, v_left_alone, pg_size_pretty(v_wal_bytes),
                CASE WHEN v_filled > 0 THEN round(v_wal_bytes / v_filled) END, v_block;
        END IF;
    END LOOP;

    v_wal_bytes := pg_wal_lsn_diff(pg_current_wal_lsn(), v_lsn_start);
    IF v_stopped THEN
        RAISE NOTICE 'Stopped after % filled versions (backfill.max_rows). Resume with backfill.start_block = %', v_filled, v_range_start;
    ELSE
        RAISE NOTICE 'Done: reached the end of the table (% blocks).', v_total_blocks;
    END IF;
    RAISE NOTICE '% versions filled, % left alone (the document has no type). WAL written: % (% bytes per filled version, whole cluster).',
        v_filled, v_left_alone, pg_size_pretty(v_wal_bytes), CASE WHEN v_filled > 0 THEN round(v_wal_bytes / v_filled) END;
END
$backfill$;
