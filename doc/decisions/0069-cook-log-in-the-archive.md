# 0069: The archive carries the cook log and restore brings it back

Date: 2026-12-14. Status: accepted. Built by issue 291. Number 0069 was the next free one when this was written; another branch may also take it. Adds to [ADR 0042](0042-export.md), [ADR 0043](0043-bringing-an-archive-back-in.md) and [ADR 0045](0045-cook-log.md), whose reasoning stands.

## Context

[ADR 0045](0045-cook-log.md) left the log out of the archive (cost 3), so a restored household started with empty logs although no lock-in is a founding rule. Out of scope: the single recipe download (it never carried household data beyond the recipe), eaters and accounts, and a recipe the household already has.

## Decision

1. **A file per cooked recipe.** `cooklog/<name>.json` beside `recipes/<name>.jsonld`, with the same `<name>`. A recipe never cooked has no file. The file is `formatVersion` (1) and `entries`, oldest first (date, then recorded time): `cookedOn` (`yyyy-MM-dd`), `scale` (`numerator`, `denominator`, exact, never rounded), `note` (left out when none) and `verdicts`, each `eater` (the name the verdict was given under), `verdict` (`Loved`, `Liked`, `Tolerated` or `Refused`) and `note` (left out when none). Who recorded an entry, when, its planned meal and ids are not written. Same JSON rules as the other files (ADR 0042 item 2). Entry time is the export's.
2. **Format version stays 1.** The addition is a new optional folder; the manifest gains `counts.cookLogEntries`, and the README says the log is present. Restore requires only `formatVersion` 1 and a `counts` object, so an archive made before this one (no `cooklog/`, no count) restores as it did, and an older Kung Food that restores a newer archive ignores the folder as it ignores `versions/`.
3. **Restore adds the log of each recipe it adds.** For a recipe restore adds, the file `cooklog/<same name>.json` is read and each entry added with a new id, recorded by the member who ran the restore at the restore's time, with no planned meal. A recipe already here is left alone, log included, so bringing the same archive in twice adds each entry once. A date that the cook log rules refuse, a scale outside them or an over-long note makes that entry unreadable; the other entries come in. A file that is not a cook log, or one made by a newer format, is listed as unreadable by its path and its recipe still comes in. `cooklog/` files count in the same size, ratio and duplicate-name guards as the other entries.
4. **Verdicts and eaters.** A verdict is kept only when the household has an eater (member or not) whose name matches the verdict's `eater` by `TextKey.Of` (accents folded, lower case, whitespace collapsed), the rule cookbook names already use here; no rule compares eater names elsewhere. The kept verdict takes that eater's id and current name. A name two eaters share keeps no verdict, and a name no one has drops it with the rest of the entry kept. Restore never creates an eater.
5. **No new port, table or API.** It reads and writes through `ICookLogRepository`, `IHouseholdRepository` and `IEaterRepository`. The restore summary is unchanged, so a dropped verdict is not counted.

## Costs accepted

1. A verdict for an eater the household lacks is lost in the restore; the archive file still has it.
2. A restored entry is recorded by the restoring member and dated as recorded then; the original recorder and time are not kept.
3. Dropped verdicts and unreadable entries are not counted in the summary (a whole unreadable file is named).

## Not chosen

1. **Creating the missing eaters.** An archive could add people to a household; ADR 0043 keeps eaters out of restore.
2. **Matching eaters by id.** Ids differ between households.
3. **Merging the log into a recipe already here.** ADR 0043 leaves such a recipe alone, and entries cannot be told apart to merge safely.
