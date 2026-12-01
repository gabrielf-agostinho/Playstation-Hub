const relativeFormatter = new Intl.RelativeTimeFormat('pt-BR', { numeric: 'auto' });
const dateTimeFormatter = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'medium' });

export function formatDuration(milliseconds: number): string {
  const totalMinutes = Math.max(0, Math.floor(milliseconds / 60_000));
  const days = Math.floor(totalMinutes / 1_440);
  const hours = Math.floor((totalMinutes % 1_440) / 60);
  const minutes = totalMinutes % 60;

  if (days > 0) {
    return `${days}d ${hours}h`;
  }
  if (hours > 0) {
    return `${hours}h ${minutes}min`;
  }
  return totalMinutes === 0 ? 'menos de 1 min' : `${minutes} min`;
}

/**
 * Describes a past instant relative to now. Instants slightly in the future (server clock ahead, or a
 * "now" signal that ticks every few seconds) are shown as "agora" rather than "em 1 segundo".
 */
export function formatRelative(iso: string, now: number): string {
  const seconds = Math.min(0, Math.round((new Date(iso).getTime() - now) / 1_000));
  if (Math.abs(seconds) < 60) {
    return relativeFormatter.format(seconds, 'second');
  }
  const minutes = Math.round(seconds / 60);
  if (Math.abs(minutes) < 60) {
    return relativeFormatter.format(minutes, 'minute');
  }
  const hours = Math.round(minutes / 60);
  if (Math.abs(hours) < 24) {
    return relativeFormatter.format(hours, 'hour');
  }
  return relativeFormatter.format(Math.round(hours / 24), 'day');
}

export function formatDateTime(iso: string): string {
  return dateTimeFormatter.format(new Date(iso));
}
