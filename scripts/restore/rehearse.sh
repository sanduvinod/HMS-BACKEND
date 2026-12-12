#!/usr/bin/env bash
# Backup / restore rehearsal helpers (SCRATCH CLUSTERS ONLY). Source this file:  source scripts/restore/rehearse.sh
# Every function works on disposable clusters under .tools/ on ports 55437+ and never touches the dev/test clusters on 55433-55436.
ROOT=/e/newfolder_new/hms-backend; T=$ROOT/.tools; B=$T/pgsql/bin
WROOT="E:/newfolder_new/hms-backend"                      # path form the .NET tests understand
pg() { local port=$1; shift; "$B/psql" -h localhost -p "$port" -U postgres "$@"; }
now_s() { date +%s.%N; }
elapsed() { python -c "print('%.1f' % ($2-$1))"; }

# startc <dirname> <port>: start a cluster detached (pg_ctl would otherwise hold the shell)
startc() {
  (nohup "$B/pg_ctl" -D "$T/$1" -o "-p $2" -l "$T/$1.log" start > "$T/$1_start.out" 2>&1 < /dev/null &)
  local i=0
  until pg "$2" -Atc "select 1" > /dev/null 2>&1; do
    sleep 1; i=$((i+1))
    if [ $i -ge ${3:-120} ]; then echo "  startc: $1 did not accept connections within ${3:-120}s (see $T/$1.log)"; return 1; fi
  done
}

# fp <port> <db> <tag>: application fingerprint (real NotificationsService) + independent SQL oracle -> .tools/fp_<tag>_{app,oracle}.tsv
fp() {
  local port=$1 db=$2 tag=$3
  ( cd "$ROOT" && HMS_FP_DB="Host=localhost;Port=$port;Database=$db;Username=postgres" HMS_FP_OUT="$WROOT/.tools/fp_${tag}_app.tsv" \
      dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Print_application_fingerprint" 2>&1 | grep -E "Failed!|error" )
  pg "$port" -d "$db" -At -F $'\t' -v px='"PressedXid"' -v pt='"PressedUtc"' -f "$ROOT/scripts/restore/oracle-fingerprint.sql" > "$T/fp_${tag}_oracle.tsv"
}

# fpcmp <tagA> <tagB>: byte comparison of both fingerprints + app-vs-oracle per-user count check inside A
fpcmp() {
  cmp -s "$T/fp_$1_app.tsv" "$T/fp_$2_app.tsv" && echo "  app fingerprint $1 == $2: IDENTICAL" || echo "  app fingerprint $1 vs $2: DIFFERENT"
  cmp -s "$T/fp_$1_oracle.tsv" "$T/fp_$2_oracle.tsv" && echo "  oracle fingerprint $1 == $2: IDENTICAL (counts + full unread-id hash)" || echo "  oracle fingerprint $1 vs $2: DIFFERENT"
}
appvsoracle() {
  python - "$T/fp_$1_app.tsv" "$T/fp_$1_oracle.tsv" <<'E'
import sys
a={l.split('\t')[0]:l.rstrip('\n').split('\t') for l in open(sys.argv[1])}
o={l.split('\t')[0]:l.rstrip('\n').split('\t') for l in open(sys.argv[2])}
print('  app vs oracle unread-count mismatches: %d of %d users' % (sum(a[k][2]!=o[k][2] for k in a), len(a)))
E
}

# amcheck <port> <db>
amcheck_db() {
  pg "$1" -d "$2" -Atc "create extension if not exists amcheck" > /dev/null
  "$B/pg_amcheck" -h localhost -p "$1" -U postgres -d "$2" --heapallindexed > "$T/amcheck_$2.txt" 2>&1
  echo "  pg_amcheck (heap + all indexes) $2: exit=$? findings_lines=$(wc -l < "$T/amcheck_$2.txt")"
}

tenant_check() {
  echo "  hospital-consistency violations (marks/exceptions): $(pg "$1" -d "$2" -Atc "select (select count(*) from \"NotificationReadMarks\" m join \"Users\" u on u.\"Id\"=m.\"UserId\" where m.\"HospitalId\" is distinct from u.\"HospitalId\") + (select count(*) from \"NotificationUnreadExceptions\" e join \"Notifications\" n on n.\"Id\"=e.\"NotificationId\" where e.\"HospitalId\" is distinct from n.\"HospitalId\")")"
  echo "  per-hospital notification counts: $(pg "$1" -d "$2" -Atc "select string_agg(c::text, '/' order by h) from (select \"HospitalId\" h, count(*) c from \"Notifications\" group by 1) q")"
}

# dyn <port> <db> <tag>: dynamic tests on a TEMPLATE COPY (<db>_t) so the restored database itself stays a pristine baseline.
# open transaction across Mark all (8 users, 8 hospitals), Mark-all tail, compaction sweep, post-workload fingerprints, amcheck, tenant check.
dyn() {
  local port=$1 db=$2 tag=$3 cs
  pg "$port" -Atc "create database ${db}_t template $db" > /dev/null || { echo "  cannot copy $db (connections open?)"; return 1; }
  cs="Host=localhost;Port=$port;Database=${db}_t;Username=postgres"
  echo "  [dynamic tests on ${db}_t] counter=$(pg "$port" -d ${db}_t -Atc 'select txid_current()') reads_before=$(pg "$port" -d ${db}_t -Atc 'select count(*) from "NotificationReads"')"
  ( cd "$ROOT" && HMS_FP_DB="$cs" HMS_FP_GUARD=1 dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Open_transaction_across_mark_all" --logger "console;verbosity=detailed" 2>&1 | grep -E "GUARD result|GUARD load-" | sed 's/^ */    /' )
  echo "  Mark-all tail: reads_after_presses=$(pg "$port" -d ${db}_t -Atc 'select count(*) from "NotificationReads"')"
  ( cd "$ROOT" && HMS_FP_DB="$cs" HMS_FP_SWEEP=1 dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Compaction_sweep_reports_outcomes" --logger "console;verbosity=detailed" 2>&1 | grep -E "SWEEP|Failed!" | sed 's/^ */  /' )
  fp "$port" "${db}_t" "${tag}_dyn"; appvsoracle "${tag}_dyn"
  amcheck_db "$port" "${db}_t"; tenant_check "$port" "${db}_t"
}

dbsize() { pg "$1" -d "$2" -Atc "select pg_size_pretty(pg_database_size('$2'))"; }
