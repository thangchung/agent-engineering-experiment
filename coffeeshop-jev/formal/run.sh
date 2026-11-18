#!/bin/sh
# Run every "SPEC CONFIG EXPECT" line of DIR/expected.txt. EXPECT = pass | fail:RuleName | fail:deadlock.
# Exit 1 when any result differs from EXPECT. Usage: formal/run.sh formal/ask-loop
dir=$1; here=$(cd "$(dirname "$0")" && pwd); bad=0
while read -r spec cfg expect; do
  case $spec in ''|\#*) continue;; esac
  out=$("$here/tlc.sh" "$dir/$spec" "$cfg" 2>&1); code=$?
  if [ $code -eq 0 ]; then got=pass
  elif echo "$out" | grep -q "Deadlock reached"; then got=fail:deadlock
  else got=fail:$(echo "$out" | sed -n 's/^Error: Invariant \(.*\) is violated.*/\1/p' | head -1); fi
  if [ "$got" = "$expect" ]; then echo "ok        $cfg -> $got"; else echo "MISMATCH  $cfg -> got $got, expected $expect"; bad=1; fi
done < "$dir/expected.txt"
exit $bad
