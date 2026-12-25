# Fonts of the public pages

The server serves these under `/c/fonts/` ([ADR 0189](../../../../doc/decisions/0189-the-public-page-in-the-apps-look.md)). Each is a copy of the Latin file of the npm package the web app uses, unchanged:

| File | Package, version | Licence |
|---|---|---|
| `inter-latin-wght-normal.woff2` | `@fontsource-variable/inter` 5.3.2 | `OFL-inter.txt` |
| `bricolage-grotesque-latin-opsz-normal.woff2` | `@fontsource-variable/bricolage-grotesque` 5.3.2 | `OFL-bricolage-grotesque.txt` |

When the web app's packages move, copy the files again and update the versions here.
