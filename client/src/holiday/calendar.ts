import type { HolidayCalendarEntryDTO } from "@/api/Api";

export const MONTH_NAMES = [
    "januar", "februar", "marts", "april", "maj", "juni",
    "juli", "august", "september", "oktober", "november", "december",
];

export const WEEKDAY_NAMES = ["Man", "Tir", "Ons", "Tor", "Fre", "Lør", "Søn"];

export function isoDate(year: number, month: number, day: number): string {
    return `${year}-${String(month + 1).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
}

// first and last day of the month, sent to the server as from/to
export function monthRange(year: number, month: number): { from: string; to: string } {
    const lastDay = new Date(year, month + 1, 0).getDate();
    return { from: isoDate(year, month, 1), to: isoDate(year, month, lastDay) };
}

export function monthGrid(year: number, month: number): (string | null)[][] {
    const daysInMonth = new Date(year, month + 1, 0).getDate();
    const mondayOffset = (new Date(year, month, 1).getDay() + 6) % 7; 

    const cells: (string | null)[] = Array(mondayOffset).fill(null);
    for (let day = 1; day <= daysInMonth; day++) cells.push(isoDate(year, month, day));
    while (cells.length % 7 !== 0) cells.push(null);

    const weeks: (string | null)[][] = [];
    for (let i = 0; i < cells.length; i += 7) weeks.push(cells.slice(i, i + 7));
    return weeks;
}


export function entriesOn(entries: HolidayCalendarEntryDTO[], day: string): HolidayCalendarEntryDTO[] {
    return entries.filter(e => (e.startDate ?? "") <= day && day <= (e.endDate ?? ""));
}