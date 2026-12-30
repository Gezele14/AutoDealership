export const DISPLAY_TIME_ZONE = 'America/Costa_Rica';
export const DISPLAY_LOCALE = 'es-CR';

/**
 * Formats a UTC ISO timestamp (or Date) into America/Costa_Rica local presentation.
 */
export function formatCostaRicaDateTime(utcDate: string | Date): string {
  const date = typeof utcDate === 'string' ? new Date(utcDate) : utcDate;
  if (Number.isNaN(date.getTime())) {
    throw new Error('Invalid UTC date value.');
  }

  return new Intl.DateTimeFormat(DISPLAY_LOCALE, {
    timeZone: DISPLAY_TIME_ZONE,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);
}
