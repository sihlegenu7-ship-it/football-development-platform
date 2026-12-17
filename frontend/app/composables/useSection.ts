import type { TeamSummary } from '~/types/api';

// The academy's sections, matching the API's AcademyManagementRules.AgeGroupOptions.
export const SECTIONS = ['U9', 'U11', 'U13', 'U15', 'U17', 'U19', 'First team'] as const;
export type Section = (typeof SECTIONS)[number];

const SECTION_LABELS: Record<Section, string> = {
  'U9': 'Under 9',
  'U11': 'Under 11',
  'U13': 'Under 13',
  'U15': 'Under 15',
  'U17': 'Under 17',
  'U19': 'Under 19',
  'First team': 'First team',
};

export function sectionLabel(section: Section) {
  return SECTION_LABELS[section];
}

// Same mapping as the API, so teams saved before sections existed ("Under 13", "u13") still match.
export function sectionOf(ageGroup?: string | null): Section | null {
  const compact = (ageGroup ?? '').replace(/[^a-z0-9]/gi, '').toUpperCase();
  if (['FIRSTTEAM', 'FIRST', 'FIRSTS'].includes(compact)) {
    return 'First team';
  }

  const code = compact.startsWith('UNDER') ? `U${compact.slice(5)}` : compact;
  return (SECTIONS as readonly string[]).includes(code) ? code as Section : null;
}

// Older sections (U19 and First team) are mostly adults, so a parent or guardian is optional there.
// Younger sections, and players not yet in a team, need one with permission recorded.
export const GUARDIAN_OPTIONAL_SECTIONS: readonly Section[] = ['U19', 'First team'];

export function guardianOptional(ageGroup?: string | null): boolean {
  const section = sectionOf(ageGroup);
  return section !== null && GUARDIAN_OPTIONAL_SECTIONS.includes(section);
}

// The section picked in the header, shared by every page. Kept in a cookie so it survives reloads
// and server rendering sees the same choice. Null means "All sections".
export function useSection() {
  const stored = useCookie<string | null>('grassroots_section', {
    default: () => null,
    sameSite: 'lax',
    path: '/',
    maxAge: 60 * 60 * 24 * 365,
  });

  // Shared app state, so every component sees a change at once; the cookie only persists it.
  const shared = useState<Section | null>('selected-section', () => sectionOf(stored.value));

  const section = computed<Section | null>({
    get: () => shared.value,
    set: (value) => {
      shared.value = value;
      stored.value = value;
    },
  });

  // Ids of the teams in the selected section; null when every section is shown.
  function teamIdsIn(teams: TeamSummary[] | null | undefined): Set<string> | null {
    if (!section.value) {
      return null;
    }
    return new Set((teams ?? []).filter(team => sectionOf(team.ageGroup) === section.value).map(team => team.id));
  }

  // True when a record for this team belongs to the selected section (always true for "All").
  function inSection(teamIds: Set<string> | null, teamId?: string | null) {
    return !teamIds || (Boolean(teamId) && teamIds.has(teamId!));
  }

  return { section, teamIdsIn, inSection };
}
