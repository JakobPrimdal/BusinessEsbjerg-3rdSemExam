import type { HttpResponse, RoleDTO } from "@/api/Api";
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
    { key: "monHours", label: "Man" },
    { key: "tueHours", label: "Tir" },
    { key: "wedHours", label: "Ons" },
    { key: "thuHours", label: "Tor" },
    { key: "friHours", label: "Fre" },
] as const;

export type WeekdayKey = (typeof WEEKDAYS)[number]["key"];
export type WeekHours = Record<WeekdayKey, string>;

// The row that applies today, from a list sorted newest first
export function currentOf<T extends { validFrom?: string }>(rows: T[], today: string): T | undefined {
    return rows.find(r => (r.validFrom ?? "") <= today);
}

export function validateHours(hours: WeekHours): string | null {
    for (const day of WEEKDAYS) {
        const value = Number(hours[day.key]);
        if (hours[day.key].trim() === "" || Number.isNaN(value)) return `Udfyld timer for ${day.label.toLowerCase()}`;
        if (value < 0 || value > 24) return "Timer pr. dag skal være mellem 0 og 24";
    }
    return null;
}

export function validateSalary(amount: string): string | null {
    const value = Number(amount);
    if (amount.trim() === "" || Number.isNaN(value)) return "Udfyld månedslønnen";
    if (value < 1 || value > 1_000_000) return "Månedslønnen skal være mellem 1 og 1.000.000 kr.";
    return null;
}

const kroner = new Intl.NumberFormat("da-DK", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const decimal = new Intl.NumberFormat("da-DK", { maximumFractionDigits: 2 });

export function formatSalary(amount?: number | null): string {
    return amount == null ? "-" : `${kroner.format(amount)} kr.`;
}

export function formatWeeklyHours(hours?: number | null): string {
    return hours == null ? "-" : `${decimal.format(hours)} t/uge`;
}

export function formatDayHours(hours?: number | null): string {
    return hours == null ? "-" : decimal.format(hours);
}

const englishErrors: Record<string, string> = {
    "Hours per day must be between 0 and 24": "Timer pr. dag skal være mellem 0 og 24",
    "Work hours can only be added to employee accounts": "Arbejdstid kan kun registreres for medarbejdere",
};

export function adminErrorMessage(e: unknown): string {
    const detail = (e as HttpResponse<unknown, { detail?: string }>)?.error?.detail;
    const status = httpStatus(e);
    if (detail && englishErrors[detail]) return englishErrors[detail];
    if (detail && (status === 400 || status === 404)) return detail;
    return errorMessage(e);
}