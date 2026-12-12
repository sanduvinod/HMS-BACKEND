PS="psql -h localhost -p 55433 -U postgres -d hms_perf_patients -Atq"
BIG=$($PS -c 'select "HospitalId" from "Patients" group by 1 order by count(*) desc limit 1')
run(){ best=999999; for i in 1 2 3; do t=$($PS -c "EXPLAIN (ANALYZE) $2" | grep "Execution Time" | sed 's/[^0-9.]//g'); best=$(echo "$t $best" | awk '{print ($1<$2)?$1:$2}'); done; echo "$1: ${best} ms (rows: $($PS -c "SELECT count(*) $base $(s $3)"))"; }
base="FROM \"Patients\" p WHERE NOT p.\"IsDeleted\" AND p.\"HospitalId\"='$BIG'"
s(){ echo "AND (lower(p.\"Uhid\") LIKE '%$1%' OR lower(p.\"FullName\") LIKE '%$1%' OR p.\"Phone\" LIKE '%$1%' OR (p.\"City\" IS NOT NULL AND lower(p.\"City\") LIKE '%$1%'))"; }
for term in sharma priya 98765 000123 zzqq sh; do
 run "'$term' page1" "SELECT * $base $(s $term) ORDER BY p.\"CreatedAtUtc\" DESC, p.\"Id\" LIMIT 20" $term
 run "'$term' count " "SELECT count(*) $base $(s $term)" $term
done
