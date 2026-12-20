# 0150: Storage quotas: one service answers the quota, 0 is no limit, a full household is a 409, only the files a member sends are refused

Date: 2026-12-20. Status: accepted.

## Context

Issue 460, the tenth slice of epic 450 ([the plan](../plans/11-instance-admin.md#slices)), on [ADR 0137](0137-storage-ledger.md) and [ADR 0145](0145-admin-households-and-model-budgets.md). A server many households use needs a limit on what one may store, set by an admin without a restart, with an override for one household. The ledger already counts every stored blob exactly.

## Decision

1. **Which quota a household has, in order:** its own (`Households.StorageQuotaMb`), else the saved server default (`ServerSettings.HouseholdStorageQuotaMb`), else `Storage:HouseholdQuotaMb` (1024). All are whole megabytes, 1 MB being 1,048,576 bytes, in `integer` columns where null is never saved and **0 is no limit**, with a check from 0 to 1,048,576 (1 TB). One interactor service, `StorageQuotas`, answers it and reads on every ask; nothing is cached. The configured value is a `StorageQuota` singleton registered by `AddKungFoodBlobs` from `StorageOptions` (the `Storage` section, beside `BlobStoreOptions`), as `ModelBudget` is registered by the models library.
2. **Why 0 means no limit in storage and in configuration.** A saved "no limit" must differ from "never saved", which falls through to the next level, so storage needs a value for it; 0 is not a quota anyone could mean, and the same word in `Storage:HouseholdQuotaMb` keeps the setting one number. The API says it with null (`storageQuotaMb: null`, `{ mb: null }`); 0 is refused there.
3. **A quota is a pure rule on `StorageQuota`** in Domain: 1 to 1,048,576 whole megabytes (`IsValidMegabytes`), or no limit. Anything else is the 400 problem `storage-quota-invalid`, checked in the handler before any write.
4. **Two refusal rules, both pure.** A single upload is refused when what the household has used is at or over the quota (`IsReached`): a photo may take a household past its quota once, because its size is judged only after it is read. An archive restore is refused when the archive's bytes are more than what is left (`Fits`), because the archive is known before it starts and a restore that began could not be stopped half way. Either is the 409 problem `storage-quota-reached`; nothing is stored and nothing recorded. A restore that has started runs to the end, so its photos are added without asking.
5. **Only the files a member sends are refused:** a recipe photo, a file import (an upload or a Google Drive file) and an archive restore. The photo of a web page import and of a Paprika file is not an upload the member can retry, so the import still drafts and the recipe saves without the photo, with the image failure `StorageFull`, which the edge says in a sentence. A page the browser sent, pasted text, the snapshot of a page, the children of an import and a photo copied from a shared cookbook are not refused: the first four are small text the member is waiting to read, and refusing them would lose a recipe for no space worth saving, and the last is a copy of what another household already stored. The quota guards the files that make a household large.
6. **Writes take the sign-up mode's advisory lock and write their audit entry in the same transaction,** as the model budget does: `storage-quota-default-set` (target kind `server`, id `Guid.Empty`, name `Storage quota`, details `1024 MB` or `No limit`), `household-storage-quota-set` (the household's id and name, the same details) and `household-storage-quota-cleared` (no details). Saving what is already there changes and records nothing and succeeds. The household column is written inside that household's scope; an unknown household is the existing 404 `no-such-household`. The Settings page saves both server defaults with one `SetServerSettings` command, the only way to save either: both are checked first, then each is saved through its repository, and recorded only when it changed.
7. **The Households list reads each household's used bytes** (a sum over its ledger rows) in the one named cross-household read, and gains the sort `storage`. The account's storage row reads `quotaBytes` from the same service.

## Costs accepted

1. Every refused-or-not upload costs two more reads: the quota and the ledger total.
2. A single upload can take a household past its quota once; the next is refused. Fixing that would mean judging a file's size before reading it, which the photo and file paths do not do.
3. The check and the store are not one transaction, so two uploads at once at the edge of the quota can both pass. The quota is a limit on growth, not an accounting guarantee.
4. A web page's photo is dropped silently at the quota, with a sentence on the import; the member can add a photo afterwards only once space is freed or the quota raised.
5. There is no way back to "never saved" for the server default from the web app, as for the budget.

## Not chosen

1. **A separate "no limit" flag column.** A second column per level for what one number can say.
2. **A 403 or 413.** The request is well formed and the household's state is what refuses it, which is a conflict; 413 already means the file is larger than the endpoint takes at all.
3. **Refusing every path that stores a blob.** A refusal in the middle of an import or a restore leaves work half done, and the member cannot act on a snapshot or a copy they did not send.
4. **Checking the quota inside `HouseholdFiles`.** It would refuse the restore's photos and the snapshots, and mix a policy into the one place that stores.
5. **Cutting a restore short at the quota.** It would leave a household with half an archive.

## Checks

The rules: Specs. The five scenarios of the issue, the other paths, the setting, the override, the recording, the invalid amounts and the Households columns and sort: Integration tier on real Postgres and the emulator, through the real handlers. The endpoints' shapes and the two problems: Web. The row's and the pages' words: Vitest.
