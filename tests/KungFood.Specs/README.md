# Specs

A spec sends a command or query through the real Wolverine bus to the real handler, with in-memory fakes in place of ports. It needs no Docker, no database and no network, and the whole project runs in a couple of seconds.

```
dotnet test --project tests/KungFood.Specs                       # specs only
dotnet test --project tests/KungFood.Integration.Tests           # AppHost, Docker needed
dotnet test --project tests/KungFood.Architecture.Tests          # dependency rules
dotnet test                                                      # everything
```

## Writing one

1. Name it as behaviour: `Pinning_a_fourth_note_is_refused_because_the_board_holds_three`.
2. Start a `SpecSystem` per spec with the fakes it needs: `SpecSystem.StartAsync(services => ..., typeof(SomeCommand).Assembly)`. The Application assembly is always scanned. Pass other assemblies only for handlers that live outside it (the example below).
3. Send the command with `system.Send<TResult>(command)`.
4. Assert on the returned result and on what the fake holds through its public surface (`system.Fake<InMemoryNoteBoard>().Notes`).

A fake is a small working implementation of one port, in memory. Write it once and reuse it.

## Do not

1. Do not mock internals or assert which methods were called, in what order, or how often. A refactor that keeps behaviour must break no spec.
2. Do not call handlers or private code directly. Go through the bus.
3. Do not reference Infrastructure, EF Core, Npgsql or Aspire. An architecture test fails the build if you do. Adapter behaviour belongs in `KungFood.Integration.Tests`.

## The example

`Example/` is a throwaway slice (a note board with a command, a handler, one port and its fake) that shows the pattern. Delete the folder when the first real spec lands in issue 44.
