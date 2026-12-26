import Link from '@docusaurus/Link';
import useBaseUrl from '@docusaurus/useBaseUrl';
import useDocusaurusContext from '@docusaurus/useDocusaurusContext';
import Layout from '@theme/Layout';
import type { ReactNode } from 'react';

import Screenshot, { type ScreenshotCrop, type ScreenshotSources } from '../components/Screenshot';
import styles from './index.module.css';

const repository = 'https://github.com/chrisdrobison/kung-food';
const runItYourself = '/docs/self-hosting';

type Item = { title: string; text: string };

const reasons: Item[] = [
  { title: 'Recipes everywhere', text: 'They sit in apps, drives and bookmarks, and most apps will not export them.' },
  { title: 'Apps that vanish', text: 'When a recipe app shuts down, your recipes can go with it.' },
  { title: 'Scaling nonsense', text: 'Scale a recipe and most apps ask for 0.33 eggs.' },
];

type Feature = { title: string; lines: [string, string]; alt: string; shot: ScreenshotSources; crop?: ScreenshotCrop };

const features: Feature[] = [
  {
    title: 'Import from anywhere',
    lines: ['Web pages, PDFs, Word files, photos and Paprika exports.', 'You check each draft before it is saved, and can undo it.'],
    alt: 'The review screen for an imported recipe, beside what was found on the page.',
    crop: { zoom: 1.23, origin: 'top right' },
    shot: {
      light: require('@site/screenshots/402-landing-page/app-import-review-desktop-light.webp').default,
      dark: require('@site/screenshots/402-landing-page/app-import-review-desktop-dark.webp').default,
      phoneLight: require('@site/screenshots/402-landing-page/app-import-review-phone-light.webp').default,
      phoneDark: require('@site/screenshots/402-landing-page/app-import-review-phone-dark.webp').default,
    },
  },
  {
    title: 'Practical scaling',
    lines: ['Amounts round to measures you own, not 0.33 cups.', 'Or scale from what you have: say 2.3 lb of chicken and the rest follows.'],
    alt: 'Scaling a recipe from 2.3 lb of chicken breast, with a rounding to 1½× offered.',
    crop: { zoom: 1.6, origin: 'center', phonePosition: 'center' },
    shot: {
      light: require('@site/screenshots/402-landing-page/app-scale-desktop-light.webp').default,
      dark: require('@site/screenshots/402-landing-page/app-scale-desktop-dark.webp').default,
      phoneLight: require('@site/screenshots/402-landing-page/app-scale-phone-light.webp').default,
      phoneDark: require('@site/screenshots/402-landing-page/app-scale-phone-dark.webp').default,
    },
  },
  {
    title: 'Your own Claude or ChatGPT',
    lines: ['Connect it to the MCP server and choose what it may do.', 'It can read recipes, fill the shopping list and plan meals.'],
    alt: 'Claude asking to connect, with a choice of what it may do.',
    crop: { zoom: 1.08, origin: 'center' },
    shot: {
      light: require('@site/screenshots/402-landing-page/app-consent-desktop-light.webp').default,
      dark: require('@site/screenshots/402-landing-page/app-consent-desktop-dark.webp').default,
      phoneLight: require('@site/screenshots/402-landing-page/app-consent-phone-light.webp').default,
      phoneDark: require('@site/screenshots/402-landing-page/app-consent-phone-dark.webp').default,
    },
  },
  {
    title: 'Plan the week, shop once',
    lines: ['A week plan with leftovers nights.', 'The shopping list merges lines, updates live for everyone and works offline.'],
    alt: 'A shopping list grouped by type of food, each line naming the recipe that needs it.',
    crop: { zoom: 1.23, origin: 'top right' },
    shot: {
      light: require('@site/screenshots/402-landing-page/app-shopping-desktop-light.webp').default,
      dark: require('@site/screenshots/402-landing-page/app-shopping-desktop-dark.webp').default,
      phoneLight: require('@site/screenshots/402-landing-page/app-shopping-phone-light.webp').default,
      phoneDark: require('@site/screenshots/402-landing-page/app-shopping-phone-dark.webp').default,
    },
  },
  {
    title: 'Cook mode',
    lines: ['One step at a time, with its ingredients beside it.', 'Timers come from the text, and the screen stays on.'],
    alt: 'Cook mode showing one step in large type, with the ingredients it uses marked and a button for its 18-minute timer.',
    shot: {
      light: require('@site/screenshots/402-landing-page/app-cook-desktop.webp').default,
      phoneLight: require('@site/screenshots/402-landing-page/app-cook-phone.webp').default,
    },
  },
  {
    title: 'One household, many eaters',
    lines: ['Share recipes and note the foods each person does not eat.', 'The plan warns you before you cook it.'],
    alt: 'A week plan warning that one meal contains peanut and another mushroom.',
    crop: { zoom: 1.2, origin: 'top right' },
    shot: {
      light: require('@site/screenshots/402-landing-page/app-plan-desktop-light.webp').default,
      dark: require('@site/screenshots/402-landing-page/app-plan-desktop-dark.webp').default,
      phoneLight: require('@site/screenshots/402-landing-page/app-plan-phone-light.webp').default,
      phoneDark: require('@site/screenshots/402-landing-page/app-plan-phone-dark.webp').default,
    },
  },
];

const principles: Item[] = [
  { title: 'AI proposes, people approve', text: 'Nothing a model writes is saved until you accept it.' },
  { title: 'Exact quantities', text: 'Amounts are stored exactly and rounded only on screen.' },
  { title: 'No lock-in', text: 'Export everything and restore it, any time.' },
  { title: 'Desktop and phone', text: 'Each gets a layout of its own.' },
];

const steps: string[] = [
  'Download the compose file and fill in its .env.',
  'Start it with docker compose up -d.',
  'Put it behind HTTPS and sign in with a passkey.',
];

function Hero(): ReactNode {
  return (
    <header className={styles.hero}>
      <div className={styles.heroText}>
        <p className={styles.badge}>In active development</p>
        <p className={styles.brand}>
          <img src={useBaseUrl('/img/logo.svg')} alt="" width={40} height={40} />
          Kung Food
        </p>
        <h1 className={styles.promise}>Every recipe you own, in one place that cooks with you.</h1>
        <p className={styles.lede}>A self-hosted recipe app for your household: import, scale, plan, shop and cook.</p>
        <div className={styles.buttons}>
          <Link className="button button--primary button--lg" to={runItYourself}>
            Run it yourself
          </Link>
          <Link className="button button--secondary button--outline button--lg" href={repository}>
            View on GitHub
          </Link>
        </div>
      </div>
      <Screenshot
        className={styles.heroShot}
        alt="A recipe in Kung Food: chipotle chicken tacos with a photo, and the ingredients and instructions side by side."
        sources={{
          light: require('@site/screenshots/402-landing-page/app-recipe-desktop-light.webp').default,
          dark: require('@site/screenshots/402-landing-page/app-recipe-desktop-dark.webp').default,
          phoneLight: require('@site/screenshots/402-landing-page/app-recipe-phone-light.webp').default,
          phoneDark: require('@site/screenshots/402-landing-page/app-recipe-phone-dark.webp').default,
        }}
      />
    </header>
  );
}

function Why(): ReactNode {
  return (
    <section className={styles.section}>
      <h2 className={styles.heading}>Why it exists</h2>
      <div className={styles.reasons}>
        {reasons.map((reason) => (
          <article key={reason.title} className={styles.reason}>
            <h3>{reason.title}</h3>
            <p>{reason.text}</p>
          </article>
        ))}
      </div>
    </section>
  );
}

function Features(): ReactNode {
  return (
    <section className={styles.section}>
      <h2 className={styles.heading}>What it does</h2>
      <div className={styles.features}>
        {features.map((feature) => (
          <article key={feature.title} className={styles.feature}>
            <Screenshot className={styles.featureShot} sources={feature.shot} crop={feature.crop} alt={feature.alt} />
            <div className={styles.featureText}>
              <h3>{feature.title}</h3>
              {feature.lines.map((line) => (
                <p key={line}>{line}</p>
              ))}
            </div>
          </article>
        ))}
      </div>
    </section>
  );
}

function Principles(): ReactNode {
  return (
    <section className={styles.principlesBand}>
      <div className={styles.section}>
        <h2 className={styles.heading}>Principles</h2>
        <ul className={styles.principles}>
          {principles.map((principle) => (
            <li key={principle.title}>
              <h3>{principle.title}</h3>
              <p>{principle.text}</p>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}

function SelfHost(): ReactNode {
  return (
    <section className={styles.section}>
      <div className={styles.selfHost}>
        <div>
          <h2 className={styles.heading}>Run it yourself</h2>
          <p className={styles.selfHostLede}>Free and open source under the AGPL. Your recipes stay on your server.</p>
          <div className={styles.buttons}>
            <Link className={`button button--lg ${styles.saffronButton}`} to={runItYourself}>
              Read the guide
            </Link>
            <Link className={`button button--lg button--outline ${styles.lightOutlineButton}`} href={repository}>
              View the code
            </Link>
          </div>
        </div>
        <ol className={styles.steps}>
          {steps.map((step) => (
            <li key={step}>{step}</li>
          ))}
        </ol>
      </div>
    </section>
  );
}

export default function Home(): ReactNode {
  const { siteConfig } = useDocusaurusContext();

  return (
    <Layout description={siteConfig.tagline}>
      <Hero />
      <main>
        <Why />
        <Features />
        <Principles />
        <SelfHost />
      </main>
    </Layout>
  );
}
