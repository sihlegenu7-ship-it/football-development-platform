import type { AcademySummary } from '~/types/api';
import type { GalleryPhoto } from './galleryPhotos';
import { CELTA_GALLERY_PHOTOS } from './galleryPhotos';
import { academyMediaUrl, mediaFolderFor } from '#shared/academyMedia';

// Photos that belong to one academy. They appear only while that academy is the one being worked in
// (a coach's own academy, or the one an administrator picked in the header). An academy's logo and
// colour come from its record (logoUrl, brandColour). The photos are not public files: they live in
// server/assets/academy-media/<folder> and only signed-in users of that academy can load them
// (see shared/academyMedia.ts).

export interface AcademyPhoto {
  src: string;
  alt: string;
  caption?: string;
  width?: number;
  height?: number;
}

export interface AcademyContent {
  // Dashboard banner, behind the page title. position is a CSS background-position.
  banner?: { src: string; position?: string };
  // Wide photo at the top of the academy page.
  feature?: AcademyPhoto;
  // A short photo story on the academy page.
  highlights?: { title: string; intro: string; photos: AcademyPhoto[] };
  // The Gallery page; the menu shows it only when there are photos.
  gallery?: GalleryPhoto[];
}

const celta = (file: string) => academyMediaUrl('celta', file);

const ACADEMY_CONTENT: { matches: (academy: AcademySummary) => boolean; content: AcademyContent }[] = [
  {
    // Celta Academy by Pereira, Evaton.
    matches: academy => mediaFolderFor(academy.name) === 'celta',
    content: {
      banner: { src: celta('academy-squad-wall.webp'), position: 'center 30%' },
      feature: {
        src: celta('squad-trophies.jpg'),
        alt: 'Celta Academy players and coaches with the academy\'s trophies',
      },
      highlights: {
        title: 'From Evaton to Vigo',
        intro: 'Academy players on their trip to Celta\'s training ground in Spain.',
        photos: [
          {
            src: celta('vigo-trip-departure.webp'),
            alt: 'Two academy players in Pereira shirts at the aircraft steps',
            caption: 'On the way',
            width: 1500,
            height: 2000,
          },
          {
            src: celta('vigo-trip-cidade-deportiva.webp'),
            alt: 'Two academy players at the entrance of Celta Cidade Deportiva',
            caption: 'At Celta Cidade Deportiva, Vigo',
            width: 1500,
            height: 2000,
          },
        ],
      },
      gallery: CELTA_GALLERY_PHOTOS,
    },
  },
];

export function academyContentFor(academy: AcademySummary | null | undefined): AcademyContent {
  if (!academy) {
    return {};
  }
  return ACADEMY_CONTENT.find(entry => entry.matches(academy))?.content ?? {};
}

// The academy's colour as CSS custom properties, for the elements that carry its look.
// The API only stores #rrggbb values, checked again here before use.
export function academyAccentStyle(academy: AcademySummary | null | undefined): Record<string, string> {
  const colour = academy?.brandColour;
  if (!colour || !/^#[0-9a-f]{6}$/i.test(colour)) {
    return {};
  }
  const value = Number.parseInt(colour.slice(1), 16);
  return {
    '--academy': colour,
    '--academy-rgb': `${(value >> 16) & 255}, ${(value >> 8) & 255}, ${value & 255}`,
  };
}
