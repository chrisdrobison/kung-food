# Clean up after a merge

1. **Confirm.** `gh pr view <n> --json state,baseRefName,headRefOid`: merged, into `main`, at the commit you last pushed. Stop and tell the user if any differs.
2. **Update `main`** in the main checkout: `git fetch origin --prune`, then `git merge --ff-only origin/main`.
3. **Remove** the merged remote branch, and the worktrees and local branches this slice made once their tree is clean and their commits are in `origin/main`. Leave the worktree this session itself runs in: it goes when the user archives the session. Leave every other worktree; it belongs to another session.
4. **Issue.** It is closed and Done on the project.
5. **Epic.** Compare its "Scope" and "Done when" with its item in `doc/plans/08-roadmap.md`.
   - Met: close it with a comment naming the leftovers, and set it Done.
   - Partly met: In Progress, with a comment on what is open.
   - "Done when" needs a real device, export or client nobody has tried, or the rest belongs to another epic: keep it open, say so, and let the user decide.
6. **Report** what now works, the project changes, what is left in the epic, and that the session can be archived. Each next slice starts in a fresh session.

## Project commands

The project is number 3, "Kung Food", owner `chrisdrobison`. Add an issue (prints its item id):

```
gh project item-add 3 --owner chrisdrobison --url <issue url> --format json --jq .id
```

Find the item id and status of an issue already there:

```
gh project item-list 3 --owner chrisdrobison --limit 400 --format json --jq '.items[]|select(.content.number==<n>)|[.id,.status]|@tsv'
```

Set its status (Todo `f75ad846`, In Progress `47fc9ee4`, Done `98236657`), then list it again to confirm, since the edit prints nothing useful:

```
gh project item-edit --project-id PVT_kwHOABu24c4Bu4eS --field-id PVTSSF_lAHOABu24c4Bu4eSzhs62jQ --id <item id> --single-select-option-id <option id>
```
