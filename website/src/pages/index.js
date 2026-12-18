import Link from '@docusaurus/Link';
import Translate, { translate } from '@docusaurus/Translate';
import Layout from '@theme/Layout';
import Heading from '@theme/Heading';
import styles from './index.module.css';

// NOTE: the API reference comes in a later stage; until then the third card leads to the live demo.
const cards = [
  {
    to: '/docs/tutorials',
    title: translate({ id: 'home.card.tutorials.title', message: 'Tutorials' }),
    text: translate({ id: 'home.card.tutorials.text', message: 'Build Northwind from scratch, chapter by chapter' }),
  },
  {
    to: '/docs',
    title: translate({ id: 'home.card.docs.title', message: 'Docs' }),
    text: translate({ id: 'home.card.docs.text', message: 'Concepts, guides and reference' }),
  },
  {
    href: 'https://polhem-northwind.onrender.com/',
    title: translate({ id: 'home.card.demo.title', message: 'Live demo' }),
    text: translate({ id: 'home.card.demo.text', message: 'The Northwind sample, built from definitions' }),
  },
];

export default function Home() {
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
          <Link className="button button--primary button--lg" to="/docs/tutorials">
            <Translate id="home.button.tutorial">Start the tutorial</Translate>
          </Link>
          <Link className="button button--secondary button--lg" href="https://polhem-northwind.onrender.com/">
            <Translate id="home.button.demo">Try the live demo</Translate>
          </Link>
        </div>
      </header>
      <main className={styles.cards}>
        {cards.map((card) => (
          <Link key={card.title} className={styles.card} to={card.to} href={card.href}>
            <Heading as="h3">{card.title}</Heading>
            <p>{card.text}</p>
          </Link>
        ))}
      </main>
    </Layout>
  );
}
