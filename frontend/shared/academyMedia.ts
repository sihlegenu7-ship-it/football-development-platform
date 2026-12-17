// Academy photos are not public files. They live in server/assets/academy-media/<folder> and are
// served at /academy-media/<folder>/<file> only to signed-in users who can see that academy
// (server/routes/academy-media/[...path].get.ts). Most of them show children.
//
// Used by the pages (app/utils/academyContent.ts) and the server, so both agree which folder
// belongs to which academy.

export const ACADEMY_MEDIA_ROUTE = '/academy-media';

export interface AcademyMediaFolder {
  folder: string;
  // Which academy record the folder belongs to, by name.
  matches: (academyName: string) => boolean;
}

export const ACADEMY_MEDIA_FOLDERS: AcademyMediaFolder[] = [
  // Celta Academy by Pereira, Evaton.
  { folder: 'celta', matches: name => /\bcelta\b/i.test(name) },
];

export function mediaFolderFor(academyName: string | null | undefined): string | null {
  if (!academyName) {
    return null;
  }
  return ACADEMY_MEDIA_FOLDERS.find(entry => entry.matches(academyName))?.folder ?? null;
}

export function academyMediaUrl(folder: string, file: string): string {
  return `${ACADEMY_MEDIA_ROUTE}/${folder}/${file}`;
}
