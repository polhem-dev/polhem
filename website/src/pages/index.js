import Link from '@docusaurus/Link';
import Translate, { translate } from '@docusaurus/Translate';
import useDocusaurusContext from '@docusaurus/useDocusaurusContext';
import Layout from '@theme/Layout';
import Heading from '@theme/Heading';
import styles from './index.module.css';

function cards(apiLink, tutorialsPath) {
  return [
    {
      to: tutorialsPath,
      title: translate({ id: 'home.card.tutorials.title', message: 'Tutorials' }),
      text: translate({ id: 'home.card.tutorials.text', message: 'Build Northwind from scratch, chapter by chapter' }),
    },
    {
      to: '/docs',
      title: translate({ id: 'home.card.docs.title', message: 'Docs' }),
      text: translate({ id: 'home.card.docs.text', message: 'Concepts, guides and reference' }),
    },
    {
      ...apiLink,
      title: translate({ id: 'home.card.api.title', message: 'API' }),
      text: translate({ id: 'home.card.api.text', message: 'The public types of every package' }),
    },
  ];
}

export default function Home() {
  const { i18n, siteConfig } = useDocusaurusContext();
  const { tutorialsPath } = siteConfig.customFields;
  // The API reference is built in the default locale only (see docusaurus.config.js), so another locale links to the
  // English pages, under the default locale's base URL. `autoAddBaseUrl` keeps this locale's base URL from being put in
  // front of it, as in the navbar's API item.
  const apiLink =
    i18n.currentLocale === i18n.defaultLocale
      ? { to: '/api' }
      : {
          href: `pathname://${i18n.localeConfigs[i18n.defaultLocale].baseUrl}api`,
          target: '_self',
          autoAddBaseUrl: false,
        };
  return (
    <Layout
      description={translate({
        id: 'home.description',
        message: 'A definition-driven .NET framework for enterprise applications',
      })}>
      <header className={styles.hero}>
        <Heading as="h1">
          <Translate id="home.title">A definition-driven .NET framework for enterprise applications</Translate>
        </Heading>
        <p className={styles.tagline}>
          <Translate id="home.tagline">
            A new screen with create, read, update and delete, list browsing and cross-table lookups is a few XML
            definition files.
          </Translate>
        </p>
        <div className={styles.buttons}>
          <Link className="button button--primary button--lg" to={tutorialsPath}>
            <Translate id="home.button.tutorial">Start the tutorial</Translate>
          </Link>
          <Link className="button button--secondary button--lg" href="https://polhem-northwind.onrender.com/">
            <Translate id="home.button.demo">Try the live demo</Translate>
          </Link>
        </div>
      </header>
      <main className={styles.cards}>
        {cards(apiLink, tutorialsPath).map((card) => (
          <Link
            key={card.title}
            className={styles.card}
            to={card.to}
            href={card.href}
            target={card.target}
            autoAddBaseUrl={card.autoAddBaseUrl}>
            <Heading as="h3">{card.title}</Heading>
            <p>{card.text}</p>
          </Link>
        ))}
      </main>
    </Layout>
  );
}
