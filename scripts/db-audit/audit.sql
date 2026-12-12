-- HMS database health audit. READ ONLY: every statement is a SELECT or SHOW over catalog / statistics views.
-- Run against a copy or a replica first:   psql -d <database> -f audit.sql
-- Statistics views reset on server restart and on pg_stat_reset(); judge "unused" indexes only after a full business cycle (a month-end).
\echo === 1. Largest tables (data + indexes) ===
SELECT c.relname AS "table", pg_size_pretty(pg_table_size(c.oid)) AS "data", pg_size_pretty(pg_indexes_size(c.oid)) AS "indexes",
       s.n_live_tup AS "live_rows_est", s.n_dead_tup AS "dead_rows_est"
FROM pg_class c JOIN pg_stat_user_tables s ON s.relid = c.oid
ORDER BY pg_total_relation_size(c.oid) DESC LIMIT 25;

\echo === 2. Tables read mostly by sequential scan (candidates for a missing index; small tables are fine) ===
SELECT relname AS "table", seq_scan, seq_tup_read, idx_scan, n_live_tup,
       CASE WHEN seq_scan + idx_scan = 0 THEN 0 ELSE round(100.0 * seq_scan / (seq_scan + idx_scan), 1) END AS "seq_pct"
FROM pg_stat_user_tables
WHERE n_live_tup > 10000 AND seq_scan > 0
ORDER BY seq_tup_read DESC LIMIT 20;

\echo === 3. Indexes never used since statistics were reset (size shown; unique / primary-key indexes enforce rules and are not removable) ===
SELECT s.relname AS "table", s.indexrelname AS "index", pg_size_pretty(pg_relation_size(s.indexrelid)) AS "size", s.idx_scan
FROM pg_stat_user_indexes s JOIN pg_index i ON i.indexrelid = s.indexrelid
WHERE s.idx_scan = 0 AND NOT i.indisunique AND NOT i.indisprimary
ORDER BY pg_relation_size(s.indexrelid) DESC LIMIT 25;

\echo === 4. Foreign keys with no index on the referencing columns (slow deletes / joins on large tables) ===
SELECT c.conrelid::regclass AS "table", c.conname AS "foreign_key", pg_size_pretty(pg_table_size(c.conrelid)) AS "table_size"
FROM pg_constraint c
WHERE c.contype = 'f'
  AND NOT EXISTS (SELECT 1 FROM pg_index i WHERE i.indrelid = c.conrelid AND (i.indkey::int2[])[0:array_length(c.conkey, 1) - 1] @> c.conkey AND c.conkey @> (i.indkey::int2[])[0:array_length(c.conkey, 1) - 1])
ORDER BY pg_table_size(c.conrelid) DESC LIMIT 25;

\echo === 5. Cache hit ratio (should stay above 99% for an OLTP workload) ===
SELECT datname, round(100.0 * blks_hit / NULLIF(blks_hit + blks_read, 0), 2) AS "cache_hit_pct", xact_commit, xact_rollback, deadlocks, temp_files, pg_size_pretty(temp_bytes) AS temp_bytes
FROM pg_stat_database WHERE datname = current_database();

\echo === 6. Dead tuples and vacuum / analyze recency (autovacuum falling behind shows here) ===
SELECT relname AS "table", n_live_tup, n_dead_tup, round(100.0 * n_dead_tup / NULLIF(n_live_tup + n_dead_tup, 0), 1) AS "dead_pct",
       last_autovacuum, last_autoanalyze, autovacuum_count
FROM pg_stat_user_tables WHERE n_dead_tup > 1000 ORDER BY n_dead_tup DESC LIMIT 20;

\echo === 7. Connections by application and state (compare with max_connections) ===
SELECT coalesce(nullif(application_name, ''), '(unnamed)') AS application, state, count(*) FROM pg_stat_activity WHERE datname = current_database() GROUP BY 1, 2 ORDER BY 3 DESC;
SHOW max_connections;

\echo === 8. Long-running transactions (hold back vacuum and the notification watermark horizon) ===
SELECT pid, now() - xact_start AS "open_for", state, left(query, 80) AS query FROM pg_stat_activity
WHERE xact_start IS NOT NULL AND now() - xact_start > interval '1 minute' AND pid <> pg_backend_pid() ORDER BY xact_start LIMIT 10;

\echo === 9. Settings that decide pool and memory behaviour ===
SELECT name, setting, unit FROM pg_settings WHERE name IN ('max_connections', 'shared_buffers', 'work_mem', 'effective_cache_size', 'maintenance_work_mem',
  'random_page_cost', 'autovacuum', 'autovacuum_vacuum_scale_factor', 'autovacuum_analyze_scale_factor', 'idle_in_transaction_session_timeout', 'statement_timeout', 'log_min_duration_statement', 'track_io_timing') ORDER BY name;

\echo === 10. pg_stat_statements (only when the extension is installed) ===
SELECT CASE WHEN EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'pg_stat_statements') THEN 'installed: query SELECT calls, mean_exec_time, rows, left(query, 100) FROM pg_stat_statements ORDER BY total_exec_time DESC LIMIT 20'
            ELSE 'not installed: add pg_stat_statements to shared_preload_libraries to rank queries by total time' END AS note;
