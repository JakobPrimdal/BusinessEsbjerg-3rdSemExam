import { formatDate, todayIso } from "@/holiday/balance";

// The two ways the accountant can see the pending requests
export type PendingView = "table" | "list";

const VIEW_KEY = "pendingRequestsView";

// The API sends times in UTC, but without the "Z" at the end ("2026-11-10T23:30:00").
// The browser would read that as local time, so the "Z" is added when it is missing.
export function parseUtc(iso: string): Date {
    const hasZone = /(Z|[+-]\d\d:\d\d)$/i.test(iso);
    return new Date(hasZone ? iso : `${iso}Z`);
}

// The day the request was sent, in the browser's (Danish) time: "10. november 2026"
export function formatSentDate(createdAt?: string | null): string {
    if (!createdAt) return "-";
    return formatDate(todayIso(parseUtc(createdAt)));
}

// Whole calendar days since the request was sent, counted in local time
export function waitingDays(createdAt: string, now: Date = new Date()): number {
    const sent = parseUtc(createdAt);
    const sentDay = new Date(sent.getFullYear(), sent.getMonth(), sent.getDate());
    const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
    return Math.max(0, Math.round((today.getTime() - sentDay.getTime()) / 86_400_000));
}

// 0 -> "Sendt i dag", 1 -> "Venter 1 dag", 6 -> "Venter 6 dage"
export function waitingLabel(days: number): string {
    if (days === 0) return "Sendt i dag";
    return days === 1 ? "Venter 1 dag" : `Venter ${days} dage`;
}

// 0 -> "Ingen anmodninger venter", 1 -> "1 anmodning venter", 3 -> "3 anmodninger venter"
export function pendingCountLabel(count: number): string {
    if (count === 0) return "Ingen anmodninger venter";
    return count === 1 ? "1 anmodning venter" : `${count} anmodninger venter`;
}

// The accountants last choice is remembered in the browser. The table is the default.
export function loadView(storage: Pick<Storage, "getItem"> | undefined = globalThis.localStorage): PendingView {
    return storage?.getItem(VIEW_KEY) === "list" ? "list" : "table";
}

export function saveView(view: PendingView, storage: Pick<Storage, "setItem"> | undefined = globalThis.localStorage) {
    storage?.setItem(VIEW_KEY, view);
}