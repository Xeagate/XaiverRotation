# Native shared GCD queue and Summoner audit

`metadata.py` converts an externally supplied, source-pinned Action table
to the small subset of fields needed by the native mock; the game data table
is not stored or redistributed. Run the matrix using that generated TSV:

```sh
dotnet run --project tests/NativeSharedQueueAudit.SmokeTests -c Release -- /path/to/metadata.tsv
```

The full matrix output lists the exact job/row admissions and native gate
checks. The 22 SMN admitted row IDs in `smn-admitted-queue-fixture.tsv` are a
minimal regression fixture generated from this checked .475 matrix, not a copy
of the action table. They let normal offline CI replay the SMN selector's
actual source paths without fetching external game data. Re-run the full matrix
when the native queue eligibility rules or source metadata are updated.

```sh
python3 tests/NativeSharedQueueAudit.SmokeTests/run-smn.py dotnet tests/NativeSharedQueueAudit.SmokeTests/smn-admitted-queue-fixture.tsv
```

The selectors and queue are native-mocked, not actual game-combat captures.
