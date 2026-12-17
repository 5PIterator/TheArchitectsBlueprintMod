# Test chamber stack

Tests pack chambers through `TestChamberSystem.BeginStack()` / `SubjectOrigin`.

- `ChamberStack.Push(width, height, support?)` — packs a subject rectangle along `+X` from the CHM origin. Support sides (`Left`/`Right`/`Top`/`Bottom`) are off unless the case sets them.
- `ChamberStack.Run(...)` — seats the player when asked, stamps support/subject cells, runs the body enumerator, then restores tiles (and waits on MP restore when needed).
- Dispose the stack (or let `using` do it) so `ReleaseActiveStack` clears the active owner.

Discovery still uses `SetupRing` / `TeardownRing` and `SetupAnchorScaffold` / `RestoreAnchorScaffold` against the same CHM origin.
