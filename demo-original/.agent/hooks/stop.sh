#!/usr/bin/env bash
# Stop hook: the agent may not finish while the tests are red.
# Exit code 0 = the agent may finish, anything else = it has to keep working.
out=$(dotnet test --nologo 2>&1 | grep -E "Failed |Expected|Actual|Passed!|Failed!|error")
if echo "$out" | grep -q "Passed!"; then exit 0; fi
echo "Tests are still failing:"
echo "$out"
exit 2
