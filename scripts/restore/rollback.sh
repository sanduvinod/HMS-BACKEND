#!/usr/bin/env bash
# Step D rollback rehearsal helpers (SCRATCH CLUSTERS ONLY). Source rehearse.sh first, then this file.
# S1 = a scratch checkout of the Stage 1 commit (0650fc7) built in Release, used to run the REAL Stage 1 application code against a rolled-back database.
S1="${S1:-/c/Users/sandu/AppData/Local/Temp/claude/s/861267806414/scratchpad/s1/hms-backend}"
ST1="20261206160000_NotificationReadWatermark"; ST2="20261206170000_NotificationCompaction"

freegb() { df -BG /e | awk 'NR==2{gsub("G","",$4); print $4}'; }
diskguard() { local f; f=$(freegb); if [ "$f" -lt "${1:-6}" ]; then echo "  DISK GUARD: only ${f} GB free, stopping"; return 1; fi; }

# fp1 <port> <db> <tag>: Stage 1 application code + oracle over the Stage 1 schema (ReadUpTo*)
fp1() {
  local port=$1 db=$2 tag=$3
  ( cd "$S1" && HMS_FP_DB="Host=localhost;Port=$port;Database=$db;Username=postgres" HMS_FP_OUT="$WROOT/.tools/fp_${tag}_app.tsv" \
      dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Print_application_fingerprint" 2>&1 | grep -E "Failed!|error" )
  pg "$port" -d "$db" -At -F $'\t' -v px='"ReadUpToXid"' -v pt='"ReadUpToUtc"' -f "$ROOT/scripts/restore/oracle-fingerprint.sql" > "$T/fp_${tag}_oracle.tsv"
}
# guard1 <port> <db>: open-transaction-across-Mark-all test with the Stage 1 code
guard1() {
  ( cd "$S1" && HMS_FP_DB="Host=localhost;Port=$1;Database=$2;Username=postgres" HMS_FP_GUARD=1 dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Open_transaction_across_mark_all" --logger "console;verbosity=detailed" 2>&1 | grep -E "GUARD result|Failed!" | sed 's/^ */  [stage1] /' )
}
guard2() {
  ( cd "$ROOT" && HMS_FP_DB="Host=localhost;Port=$1;Database=$2;Username=postgres" HMS_FP_GUARD=1 dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Open_transaction_across_mark_all" --logger "console;verbosity=detailed" 2>&1 | grep -E "GUARD result|Failed!" | sed 's/^ */  [stage2] /' )
}
sweep2() {
  ( cd "$ROOT" && HMS_FP_DB="Host=localhost;Port=$1;Database=$2;Username=postgres" HMS_FP_SWEEP=1 dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Compaction_sweep_reports_outcomes" --logger "console;verbosity=detailed" 2>&1 | grep -E "SWEEP|Failed!" | sed 's/^ */  /' )
}
work2() { # port db press|create
  ( cd "$ROOT" && HMS_FP_DB="Host=localhost;Port=$1;Database=$2;Username=postgres" HMS_FP_WORK=$3 dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Workload_press_or_create" --logger "console;verbosity=detailed" 2>&1 | grep -E "WORK|Failed!" | sed 's/^ */  /' )
}
mig() { # port db target(migration id | latest) -> exit status of the migrator test
  ( cd "$ROOT" && HMS_MIG_DB="Host=localhost;Port=$1;Database=$2;Username=postgres;Command Timeout=0" HMS_MIG_TARGET=$3 dotnet test HMS.Tests -c Release --no-build --filter "FullyQualifiedName~Migrate_scratch_database_to_target" --logger "console;verbosity=detailed" 2>&1 | grep -E "MIGRATED|Failed!|error|Exception" | head -5 | sed 's/^ */  /' )
}

# digests: notifications + reads must never change by a migration; the marks digest is taken over the press columns (Stage 2: Pressed*, Stage 1: ReadUpTo*)
immut() { pg "$1" -d "$2" -Atc "select (select count(*)||':'||md5(string_agg(\"Id\"::text||'/'||\"HospitalId\"::text||'/'||\"MenuKey\", ',' order by \"Id\")) from \"Notifications\") || ' reads=' || (select count(*)||':'||sum(hashtextextended(\"NotificationId\"::text||\"UserId\"::text,0)::numeric) from \"NotificationReads\")"; }
has_pressed() { [ "$(pg "$1" -d "$2" -Atc "select count(*) from information_schema.columns where table_name='NotificationReadMarks' and column_name='PressedXid'")" = "1" ]; }
marks_press_digest() { # the user's own press per mark
  if has_pressed "$1" "$2"; then
    pg "$1" -d "$2" -Atc "select count(*)||':'||coalesce(md5(string_agg(\"UserId\"::text||'|'||\"MenuKey\"||'|'||coalesce(\"HospitalId\"::text,'')||'|'||\"PressedXid\"||'|'||\"PressedUtc\"::text, ',' order by \"UserId\",\"MenuKey\")),'') from \"NotificationReadMarks\" where \"PressedXid\" is not null"
  else
    pg "$1" -d "$2" -Atc "select count(*)||':'||coalesce(md5(string_agg(\"UserId\"::text||'|'||\"MenuKey\"||'|'||coalesce(\"HospitalId\"::text,'')||'|'||\"ReadUpToXid\"||'|'||\"ReadUpToUtc\"::text, ',' order by \"UserId\",\"MenuKey\")),'') from \"NotificationReadMarks\""
  fi
}
state() {
  local ex="n/a" co="n/a"
  if has_pressed "$1" "$2"; then
    ex=$(pg "$1" -d "$2" -Atc 'select count(*) from "NotificationUnreadExceptions"'); co=$(pg "$1" -d "$2" -Atc 'select count(*) from "NotificationReadMarks" where "PressedXid" is null')
  fi
  echo "  state $2: last migration=$(pg "$1" -d "$2" -Atc 'select max("MigrationId") from "__EFMigrationsHistory"' | cut -c1-40) marks=$(pg "$1" -d "$2" -Atc 'select count(*) from "NotificationReadMarks"') compaction-only marks=$co exceptions=$ex"
}
perhosp() { python - "$1" <<'E'
import sys,collections
d=collections.Counter()
for l in open(sys.argv[1]):
    p=l.rstrip('\n').split('\t'); d[p[1]]+=int(p[2])
print('  unread per hospital:', '/'.join(str(d[k]) for k in sorted(d)))
E
}
# cmpfp <a> <b> <label>: exact comparisons of the app and oracle fingerprints
cmpfp() {
  local a=$(cmp -s "$T/fp_$1_app.tsv" "$T/fp_$2_app.tsv" && echo IDENTICAL || echo DIFFERENT) o=$(cmp -s "$T/fp_$1_oracle.tsv" "$T/fp_$2_oracle.tsv" && echo IDENTICAL || echo DIFFERENT)
  echo "  [$3] app $1 vs $2: $a | oracle $1 vs $2: $o"
  if [ "$a" = DIFFERENT ]; then python - "$T/fp_$1_app.tsv" "$T/fp_$2_app.tsv" <<'E'
import sys
a={l.split('\t')[0]:l.rstrip('\n').split('\t') for l in open(sys.argv[1])}
b={l.split('\t')[0]:l.rstrip('\n').split('\t') for l in open(sys.argv[2])}
cnt=[k for k in a if a[k][2]!=b[k][2]]; lst=[k for k in a if a[k][4:]!=b[k][4:]]
print('      users with a different unread count: %d of %d (total %d -> %d); with a different list: %d' % (len(cnt),len(a),sum(int(a[k][2]) for k in a),sum(int(b[k][2]) for k in a),len(lst)))
E
  fi
}

# rb_cycle <label> <port> <db>: on a TEMPLATE COPY (<db>_rb) of a pristine restored database:
#  Stage 2 workload (presses, compaction, new notifications, open-transaction Mark all, compaction again) -> fingerprint
#  -> migration Down to Stage 1 -> Stage 1 application + oracle (must equal the Stage 2 state) -> open-transaction test with Stage 1 code
#  -> migration Up again -> Stage 2 application + oracle -> compaction again (must be invisible) -> amcheck, tenant, per-hospital totals.
rb_cycle() {
  local label=$1 port=$2 db=$3 w="${3}_rb" s=$(now_s)
  diskguard 6 || return 1
  pg "$port" -Atc "create database $w template $db" > /dev/null || { echo "  cannot copy $db"; return 1; }
  echo "== [$label] copy $w created, size $(dbsize $port $w), counter $(pg $port -d $w -Atc 'select txid_current()'), free $(freegb) GB"
  state "$port" "$w"; fp "$port" "$w" "${label}_p0"
  echo "-- stage 2 workload"; work2 "$port" "$w" press; sweep2 "$port" "$w"; work2 "$port" "$w" create; guard2 "$port" "$w"; sweep2 "$port" "$w"
  fp "$port" "$w" "${label}_s2"; appvsoracle "${label}_s2"; perhosp "$T/fp_${label}_s2_oracle.tsv"; state "$port" "$w"
  local I0 M0 I1 M1; I0=$(immut "$port" "$w"); M0=$(marks_press_digest "$port" "$w")
  echo "-- rollback to Stage 1 (EF migration Down)"; mig "$port" "$w" "$ST1"; state "$port" "$w"
  I1=$(immut "$port" "$w"); M1=$(marks_press_digest "$port" "$w")
  [ "$I0" = "$I1" ] && echo "  notifications+reads untouched by the rollback: YES ($I1)" || echo "  notifications+reads CHANGED: $I0 vs $I1"
  [ "$M0" = "$M1" ] && echo "  marks after rollback == the users' own presses before: YES ($M1)" || echo "  marks DIFFER from the presses: $M0 vs $M1"
  fp1 "$port" "$w" "${label}_s1"; cmpfp "${label}_s2" "${label}_s1" "rolled back vs stage 2 state"; appvsoracle "${label}_s1"; perhosp "$T/fp_${label}_s1_oracle.tsv"
  echo "-- Stage 1 code: open transaction across Mark all, on the rolled-back data"; guard1 "$port" "$w"; fp1 "$port" "$w" "${label}_s1g"; appvsoracle "${label}_s1g"
  echo "-- re-apply Stage 2 (migration Up)"; mig "$port" "$w" latest; state "$port" "$w"
  fp "$port" "$w" "${label}_s2b"; cmpfp "${label}_s1g" "${label}_s2b" "re-applied vs Stage 1 after its test"; appvsoracle "${label}_s2b"
  echo "-- compaction again after re-apply"; sweep2 "$port" "$w"; fp "$port" "$w" "${label}_s2c"; cmpfp "${label}_s2b" "${label}_s2c" "compaction invisible"
  amcheck_db "$port" "$w"; tenant_check "$port" "$w"; perhosp "$T/fp_${label}_s2c_oracle.tsv"
  echo "== [$label] done in $(elapsed $s $(now_s)) s, size $(dbsize $port $w), free $(freegb) GB"
}

# alld <port> <db>: digest of all Stage 2 notification-state tables (marks with every column, exceptions, compaction states)
alld() { pg "$1" -d "$2" -Atc "select (select count(*)||':'||coalesce(md5(string_agg(m::text, ',' order by m.\"UserId\", m.\"MenuKey\")),'') from \"NotificationReadMarks\" m) || ' exc=' || (select count(*)||':'||coalesce(md5(string_agg(e::text, ',' order by e.\"UserId\", e.\"NotificationId\")),'') from \"NotificationUnreadExceptions\" e) || ' cs=' || (select count(*) from \"NotificationCompactionStates\")"; }

# int_cycle <label> <port> <db> <terminate|crash> <pgdir>: INTERRUPTED rollback on a template copy (<db>_int).
# The Down migration runs in one transaction; a lock held on NotificationUnreadExceptions blocks its last DROP after the mark rewrite is done,
# then the migrator backend is terminated (terminate) or the whole cluster is crash-stopped (crash). Nothing may change; the retry must succeed.
int_cycle() {
  local label=$1 port=$2 db=$3 mode=$4 dir=$5 w="${3}_int2" s=$(now_s)
  diskguard 5 || return 1
  pg "$port" -Atc "create database $w template $db" > /dev/null || return 1
  echo "== [$label/$mode] copy $w, free $(freegb) GB"
  work2 "$port" "$w" press; sweep2 "$port" "$w"; work2 "$port" "$w" create; sweep2 "$port" "$w"
  fp "$port" "$w" "${label}_i0"; state "$port" "$w"
  local A0 I0 P0; A0=$(alld "$port" "$w"); I0=$(immut "$port" "$w"); P0=$(marks_press_digest "$port" "$w"); echo "  before: $A0"
  # hold the lock, start the rollback, wait until it is blocked
  ( nohup "$B/psql" -h localhost -p "$port" -U postgres -d "$w" -c "begin; lock table \"NotificationUnreadExceptions\" in access exclusive mode; select pg_sleep(900);" > "$T/int_${label}_lock.out" 2>&1 < /dev/null & )
  sleep 3
  ( nohup bash -c "source $ROOT/scripts/restore/rehearse.sh; source $ROOT/scripts/restore/rollback.sh; mig $port $w $ST1" > "$T/int_${label}_mig.out" 2>&1 < /dev/null & )
  local i=0; until [ "$(pg "$port" -d "$w" -Atc "select count(*) from pg_stat_activity where datname='$w' and wait_event_type='Lock' and query ilike 'DROP TABLE%'")" -ge 1 ]; do sleep 2; i=$((i+1)); [ $i -ge 150 ] && { echo "  migrator never blocked"; return 1; }; done
  echo "  rollback is blocked at DROP TABLE after $(( i*2 )) s; other sessions still read the old marks (uncommitted rewrite invisible): $([ "$(pg "$port" -d "$w" -Atc 'select count(*)||chr(58)||md5(string_agg(m::text, chr(44) order by m."UserId", m."MenuKey")) from "NotificationReadMarks" m')" = "$(echo "$A0" | cut -d' ' -f1)" ] && echo yes || echo NO); blocked migrator backend still open: $(pg "$port" -d "$w" -Atc "select count(*) from pg_stat_activity where datname='$w' and wait_event_type='Lock'")"
  if [ "$mode" = terminate ]; then
    pg "$port" -d "$w" -Atc "select pg_terminate_backend(pid) from pg_stat_activity where datname='$w' and wait_event_type='Lock' and query ilike 'DROP TABLE%'" > /dev/null
    sleep 3; pg "$port" -d "$w" -Atc "select pg_terminate_backend(pid) from pg_stat_activity where datname='$w' and query like '%pg_sleep(900)%' and pid<>pg_backend_pid()" > /dev/null
    echo "  migrator backend terminated; migrator output: $(grep -cE 'Failed|error|Exception' $T/int_${label}_mig.out) error lines"
  else
    "$B/pg_ctl" -D "$T/$dir" stop -m immediate > /dev/null 2>&1; echo "  cluster stopped with -m immediate (crash) while blocked"
    sleep 3; startc "$dir" "$port" 300 || return 1; echo "  restarted; counter $(pg $port -Atc 'select txid_current()'); crash recovery log: $(grep -ciE 'redo|recovery' $T/$dir.log) lines"
    pg "$port" -d "$w" -Atc "select pg_terminate_backend(pid) from pg_stat_activity where datname='$w' and pid<>pg_backend_pid()" > /dev/null
  fi
  state "$port" "$w"
  [ "$(alld "$port" "$w")" = "$A0" ] && echo "  all notification-state tables identical to before the attempt: YES" || echo "  TABLES CHANGED: $(alld $port $w)"
  [ "$(immut "$port" "$w")" = "$I0" ] && echo "  notifications+reads identical: YES" || echo "  notifications/reads CHANGED"
  echo "  amcheck after interruption:"; amcheck_db "$port" "$w"
  fp "$port" "$w" "${label}_i1"; cmpfp "${label}_i0" "${label}_i1" "after interrupted rollback"
  echo "-- retry the rollback"; mig "$port" "$w" "$ST1"; state "$port" "$w"
  [ "$(marks_press_digest "$port" "$w")" = "$P0" ] && echo "  marks == the users' own presses: YES" || echo "  marks differ from presses"
  [ "$(immut "$port" "$w")" = "$I0" ] && echo "  notifications+reads identical: YES" || echo "  notifications/reads CHANGED"
  fp1 "$port" "$w" "${label}_i2"; cmpfp "${label}_i0" "${label}_i2" "Stage 1 after retried rollback"; appvsoracle "${label}_i2"
  echo "-- re-apply"; mig "$port" "$w" latest; state "$port" "$w"
  fp "$port" "$w" "${label}_i3"; cmpfp "${label}_i2" "${label}_i3" "re-applied vs Stage 1"; appvsoracle "${label}_i3"
  amcheck_db "$port" "$w"; tenant_check "$port" "$w"; perhosp "$T/fp_${label}_i3_oracle.tsv"
  echo "== [$label/$mode] done in $(elapsed $s $(now_s)) s, free $(freegb) GB"
}
