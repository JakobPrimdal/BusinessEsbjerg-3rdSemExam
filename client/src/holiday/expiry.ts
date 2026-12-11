import type { HolidayAccountDTO } from "@/api/Api";
import { formatDate, formatHours, periodLabel, typeLabel, usageState } from "@/holiday/balance";

// At or below this many days the warning turns red (same limit as the accountant's "Udløber snart" page)
export const URGENT_DAYS = 30;

// The accounts the backend has flagged (open, hours left, last day within 3 months), nearest last day first
export function expiringAccounts(accounts: HolidayAccountDTO[]): HolidayAccountDTO[] {
  return accounts
    .filter(a => a.expiresSoon)
    .sort((a, b) => (a.usageEnd ?? "").localeCompare(b.usageEnd ?? ""));
}

export function isUrgent(account: HolidayAccountDTO): boolean {
  return (account.daysUntilExpiry ?? 0) <= URGENT_DAYS;
}

// 0 -> "i dag", 1 -> "i morgen", 20 -> "om 20 dage"
export function daysLeftLabel(days: number): string {
  if (days <= 0) return "i dag";
  if (days === 1) return "i morgen";
  return `om ${days} dage`;
}

export type NextExpiry = { date: string; hours: number };

// Of the hours that can be used today, which run out first? Shown on the summary cards.
export function nextExpiry(accounts: HolidayAccountDTO[], holidayType: string, today: string): NextExpiry | null {
  let next: NextExpiry | null = null;

  for (const account of accounts) {
    const hours = account.balanceHours ?? 0;
    const date = account.usageEnd;
    if (account.holidayType !== holidayType || hours <= 0 || !date) continue;
    if (usageState(account, today) !== "now") continue;

    if (!next || date < next.date) next = { date, hours };
    else if (date === next.date) next.hours += hours;
  }
  return next;
}

// "6. ferieuge · Optjent i 2025: 22,2 timer skal holdes senest 30. april 2027 (om 20 dage)."
export function expiryWarningText(account: HolidayAccountDTO): string {
  const hours = formatHours(account.balanceHours ?? 0);
  const days = daysLeftLabel(account.daysUntilExpiry ?? 0);
  return `${typeLabel(account.holidayType)} · ${periodLabel(account)}: ${hours} skal holdes senest ${formatDate(account.usageEnd)} (${days}).`;
}
