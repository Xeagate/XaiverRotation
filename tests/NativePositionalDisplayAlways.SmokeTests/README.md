# Persistent positional display native-mocked route

The generated fixture copies the actual `WantsPositionalForecast`, `FooterText`
and `PositionalHint` method bodies from the selected source and supplies minimal
client/target/receipt stubs. It exercises all 21 PvE jobs, levels 1–100, four
old saved display/AI flag combinations, 32 login/death/transition/cutscene/PvP
contexts, six actual role caption names and sides, manual/automatic selection,
stale/invalid target, waiting/timeline and changed job. This is not a live game or
movement test; combat/AI permissions stay independent.

```sh
python tests/NativePositionalDisplayAlways.SmokeTests/run-route.py old=HEAD^ # previous source before this patch
 dotnet run --project tests/NativePositionalDisplayAlways.SmokeTests # expected fail
python tests/NativePositionalDisplayAlways.SmokeTests/run-route.py
 dotnet run --project tests/NativePositionalDisplayAlways.SmokeTests # expected pass
```

The core smoke covers the display policy and existing positional forecasts independently.
