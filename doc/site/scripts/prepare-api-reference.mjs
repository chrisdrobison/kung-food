// Writes what the API reference page loads into vendor/ (ADR 0121): the API's OpenAPI golden file with the page's
// intro and an example server added, and Scalar's standalone bundle at the version package-lock.json pins.
// Runs before `docusaurus build` and `start`.
import { cpSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const site = dirname(dirname(fileURLToPath(import.meta.url)));
const goldenFile = join(site, '..', '..', 'src', 'web', 'openapi.json');
const bundle = join(site, 'node_modules', '@scalar', 'api-reference', 'dist', 'browser', 'standalone.js');
const target = join(site, 'vendor');

const intro = `The HTTP API the Kung Food web app itself uses. It changes with the app.

Every path is on your own server: a site at \`https://recipes.example.com\` answers at \`https://recipes.example.com/api/...\`. There is no public server, so this page only reads.

Sign in through the web app; the API reads the \`kf.session\` cookie it sets. Every write (anything but GET and HEAD) also sends the header \`X-KF-Request: 1\`. Paths under \`/api/households/{householdId}\` answer only members of that household.

Access tokens and OAuth connections are for the MCP server, not this API: see [Connect Claude or ChatGPT](/docs/connect).`;

const document = JSON.parse(readFileSync(goldenFile, 'utf8'));
document.info = { ...document.info, description: intro };
document.servers = [{ url: 'https://recipes.example.com', description: 'Your own server (an example)' }];

rmSync(target, { recursive: true, force: true });
mkdirSync(target, { recursive: true });
writeFileSync(join(target, 'openapi.json'), JSON.stringify(document));
cpSync(bundle, join(target, 'scalar', 'standalone.js'));
console.log('Wrote openapi.json and the Scalar bundle for the API reference.');
