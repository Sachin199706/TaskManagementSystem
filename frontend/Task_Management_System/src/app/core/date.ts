/** Today's date where the user is, as yyyy-mm-dd. */
export function localToday(): string {
  const now = new Date();
  return [now.getFullYear(), now.getMonth() + 1, now.getDate()]
    .map(n => String(n).padStart(2, '0')).join('-');
}

/** A task is overdue from the day after its due date, in the user's own time zone. */
export function isOverdue(dueDate: string): boolean {
  return dueDate.substring(0, 10) < localToday();
}
