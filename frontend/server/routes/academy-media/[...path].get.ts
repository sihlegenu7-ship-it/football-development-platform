import { createHash } from 'node:crypto';
import { ACADEMY_MEDIA_FOLDERS } from '#shared/academyMedia';

// Serves academy photos (server/assets/academy-media) to signed-in users who can see that
// academy: administrators every academy, a coach only their own. Anyone else gets a plain 404,
// which says nothing about whether a photo exists. The photos are bundled into the server, never
// copied to the public folder, so there is no address that skips this check.

const CONTENT_TYPES: Record<string, string> = {
  jpg: 'image/jpeg',
  jpeg: 'image/jpeg',
  png: 'image/png',
  webp: 'image/webp',
};

// Which academies a session can see, as the API reports them. Kept briefly so a gallery of
// 70 photos costs one API call, not 70. Keyed by a hash so tokens are not kept in memory as is.
const ACCESS_TTL_MS = 5 * 60 * 1000;
const ACCESS_CACHE_LIMIT = 500;
const accessCache = new Map<string, { names: string[]; expires: number }>();

function notFound() {
  return createError({ statusCode: 404, statusMessage: 'Not found' });
}

async function academyNamesFor(event: Parameters<typeof backendUrl>[0], token: string): Promise<string[]> {
  const key = createHash('sha256').update(token).digest('hex');
  const now = Date.now();
  const cached = accessCache.get(key);
  if (cached && cached.expires > now) {
    return cached.names;
  }

  let names: string[] = [];
  try {
    const response = await fetch(backendUrl(event, 'api/academies'), {
      headers: { Authorization: `Bearer ${token}`, Accept: 'application/json' },
      redirect: 'manual',
    });
    if (response.ok) {
      const academies = await response.json() as { name?: unknown }[];
      names = academies.map(academy => String(academy.name ?? '')).filter(Boolean);
    }
  }
  catch {
    // API unreachable: no access this time, and nothing cached.
    return [];
  }

  if (accessCache.size >= ACCESS_CACHE_LIMIT) {
    for (const [entryKey, entry] of accessCache) {
      if (entry.expires <= now || accessCache.size >= ACCESS_CACHE_LIMIT) {
        accessCache.delete(entryKey);
      }
    }
  }
  accessCache.set(key, { names, expires: now + ACCESS_TTL_MS });
  return names;
}

export default defineEventHandler(async (event) => {
  // Only plain names: letters, digits, dot, dash and underscore; no "..", no hidden files.
  const segments = (getRouterParam(event, 'path') ?? '').split('/').filter(Boolean);
  if (segments.length < 2 || segments.some(segment => !/^[a-z0-9_-][a-z0-9._-]*$/i.test(segment) || segment.includes('..'))) {
    throw notFound();
  }

  const extension = segments.at(-1)!.split('.').pop()!.toLowerCase();
  const contentType = CONTENT_TYPES[extension];
  const folder = ACADEMY_MEDIA_FOLDERS.find(entry => entry.folder === segments[0]);
  if (!contentType || !folder) {
    throw notFound();
  }

  const token = getCookie(event, TOKEN_COOKIE);
  if (!token) {
    throw notFound();
  }
  const names = await academyNamesFor(event, token);
  if (!names.some(name => folder.matches(name))) {
    throw notFound();
  }

  const file = await useStorage('assets:server').getItemRaw(['academy-media', ...segments].join(':'));
  if (!file) {
    throw notFound();
  }

  setResponseHeaders(event, {
    'Content-Type': contentType,
    // Browser cache only (never a shared cache), and only for the person who loaded it.
    'Cache-Control': 'private, max-age=3600',
    'Vary': 'Cookie',
    'X-Content-Type-Options': 'nosniff',
  });
  return file;
});
