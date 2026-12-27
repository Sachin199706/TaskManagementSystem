/** A task is overdue from the day after its due date, in the user's own time zone. */
export function isOverdue(dueDate: string): boolean {
  const now = new Date();
  const today = [now.getFullYear(), now.getMonth() + 1, now.getDate()]
    .map(n => String(n).padStart(2, '0')).join('-');
  return dueDate.substring(0, 10) < today;
}
