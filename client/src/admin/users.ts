import type { HttpResponse, RoleDTO, WorkDayDTO, WorkHourDTO } from "@/api/Api";
import { UserRole } from "@/api/Api";
import { errorMessage, httpStatus } from "@/api/errors";

export const ROLE_OPTIONS = [
    { value: "User", label: "Medarbejder" },
    { value: "Accountant", label: "Ferieansvarlig" },
    { value: "Admin", label: "Administrator" },
];

export function roleLabel(role?: RoleDTO | null): string {
    switch (role?.id) {
        case UserRole.User:
            return "Medarbejder";
        case UserRole.Accountant:
            return "Ferieansvarlig";
        case UserRole.Admin:
            return "Administrator";
        default:
            return "-";
    }
}

export function isEmployee(role?: RoleDTO | null): boolean {
    return role?.id === UserRole.User;
}

// The weekdays an admin fills in. Weekends are always 0 hours.
export const WEEKDAYS = [
    { key: "mon", label: "Man" },
    { key: "tue", label: "Tir" },
    { key: "wed", label: "Ons" },
    { key: "thu", label: "Tor" },
    { key: "fri", label: "Fre" },
] as const;

export type WeekdayKey = (typeof WEEKDAYS)[number]["key"];
export type WeekTimes = Record<WeekdayKey, { start: string; end: string }>;

// The row that applies today, from a list sorted newest first
export function currentOf<T extends { validFrom?: string; isActive?: boolean }>(rows: T[], today: string): T | undefined {
    return rows.find(r => r.isActive !== false && (r.validFrom ?? "") <= today);
}

// "" = day off. Times from <input type="time"> are "HH:mm", so they compare correctly as text.
export function validateTimes(times: WeekTimes): string | null {
    for (const day of WEEKDAYS) {
        const { start, end } = times[day.key];
        if (!start && !end) continue;
        if (!start || !end) return `${day.label}: udfyld både start og slut, eller ingen af dem`;
        if (end <= start) return `${day.label}: slut skal være efter start`;
    }
    return null;
}

function minutesOf(time: string): number {
    const [hours, minutes] = time.split(":").map(Number);
    return hours! * 60 + minutes!;
}

// Total weekly hours of the times typed in, for the live total in the form
export function weeklyHoursOf(times: WeekTimes): number {
    let minutes = 0;
    for (const day of WEEKDAYS) {
        const { start, end } = times[day.key];
        if (start && end && end > start) minutes += minutesOf(end) - minutesOf(start);
    }
    return minutes / 60;
}

// The form's starting values: the current schedule, or 08:00-15:24 (37 h) if there is none
export function timesOf(row?: WorkHourDTO) {
    const pick = (day?: WorkDayDTO | null) =>
        row ? { start: day?.start ?? "", end: day?.end ?? "" } : { start: "08:00", end: "15:24" };
    return {
        mon: pick(row?.mon),
        tue: pick(row?.tue),
        wed: pick(row?.wed),
        thu: pick(row?.thu),
        fri: pick(row?.fri),
    } satisfies WeekTimes;
}

const decimal = new Intl.NumberFormat("da-DK", { maximumFractionDigits: 2 });

export function formatWeeklyHours(hours?: number | null): string {
    return hours == null ? "-" : `${decimal.format(hours)} t/uge`;
}

export function formatDayTimes(day?: WorkDayDTO | null): string {
    return day?.start && day?.end ? `${day.start}–${day.end}` : "Fridag";
}

const englishErrors: Record<string, string> = {
    "Work hours can only be added to employee accounts": "Arbejdstid kan kun registreres for medarbejdere",
    "The change can only be valid from today or later": "Ændringen kan tidligst gælde fra i dag",
    "A schedule change must start on a monday": "En ændring af arbejdstid skal starte på en mandag",
    "A later schedule already exists for this employee": "Der findes allerede en senere arbejdstid for medarbejderen",
    "A schedule needs at least one working day": "Arbejdstiden skal have mindst én arbejdsdag",
    "The employee has undecided holiday requests that must be decided first": "Medarbejderen har ubehandlede ferieanmodninger, som skal afgøres først"
};

export function adminErrorMessage(e: unknown): string {
    const detail = (e as HttpResponse<unknown, { detail?: string }>)?.error?.detail;
    const status = httpStatus(e);
    if (detail && englishErrors[detail]) return englishErrors[detail];
    if (detail && (status === 400 || status === 404)) return detail;
    return errorMessage(e);
}