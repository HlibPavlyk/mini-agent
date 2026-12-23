---
name: run-tests
description: how to run this project's tests and read the failures
---
Run the tests only with this command (it removes the noise):

    dotnet test --nologo 2>&1 | grep -E "Failed |Expected|Actual|Passed!|Failed!|error"

How to read the output:
- "Failed Shop.PriceCalculatorTests.<Name>" is a failing test.
- "Expected" is what should come out, "Actual" is what the code returned.
- "Passed!" at the end means all tests passed.
- Lines with "error CS" mean the code does not compile; fix it.
