import { useBaseUrlUtils } from '@docusaurus/useBaseUrl';
import clsx from 'clsx';
import type { CSSProperties, ReactNode } from 'react';

import styles from './Screenshot.module.css';

export type ScreenshotSources = {
  light: string;
  dark?: string;
  phoneLight?: string;
  phoneDark?: string;
};

export type ScreenshotCrop = {
  /** Wide screenshot: how far to zoom in, and the CSS transform-origin to zoom towards. */
  zoom?: number;
  origin?: string;
  /** Phone screenshot: the CSS object-position of the part shown. */
  phonePosition?: string;
};

type Props = {
  sources: ScreenshotSources;
  alt: string;
  crop?: ScreenshotCrop;
  className?: string;
};

const phoneQuery = '(max-width: 700px)';

function Picture({ wide, phone, alt, className }: { wide: string; phone?: string; alt: string; className?: string }): ReactNode {
  const { withBaseUrl } = useBaseUrlUtils();
  return (
    <picture className={className}>
      {phone && <source media={phoneQuery} srcSet={withBaseUrl(phone)} />}
      <img className={styles.image} src={withBaseUrl(wide)} alt={alt} loading="lazy" decoding="async" />
    </picture>
  );
}

export default function Screenshot({ sources, alt, crop = {}, className }: Props): ReactNode {
  const { light, dark, phoneLight, phoneDark } = sources;
  const style = {
    '--shot-zoom': crop.zoom ?? 1,
    '--shot-origin': crop.origin ?? 'top left',
    '--shot-phone-position': crop.phonePosition ?? 'top left',
  } as CSSProperties;
  return (
    <div className={clsx(styles.frame, className)} style={style}>
      {dark ? (
        <>
          <Picture className={styles.lightOnly} wide={light} phone={phoneLight} alt={alt} />
          <Picture className={styles.darkOnly} wide={dark} phone={phoneDark ?? phoneLight} alt={alt} />
        </>
      ) : (
        <Picture wide={light} phone={phoneLight} alt={alt} />
      )}
    </div>
  );
}
