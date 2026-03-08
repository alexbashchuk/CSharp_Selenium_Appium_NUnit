dotnet test --no-build -c Debug -v diag ^
  --logger "trx;LogFileName=TestResults.trx" ^
  --results-directory TestResults ^
  > test_console.log 2>&1