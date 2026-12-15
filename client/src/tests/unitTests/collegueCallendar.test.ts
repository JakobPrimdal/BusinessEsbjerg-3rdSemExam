import { describe, expect, test } from "bun:test";
import type { HolidayCalendarEntryDTO } from "@/api/Api";
import { entriesOn, monthGrid, monthRange } from "@/holiday/calendar";

describe("collegue calendar", () => {
    test("month range covers the whole month", () => {
        expect(monthRange(2027, 1)).toEqual({ from: "2027-02-01", to: "2027-02-28" });
        expect(monthRange(2028, 1)).toEqual({ from: "2028-02-01", to: "2028-02-29" });
    });

    test("weeks start on Monday", () => {
        // 1 December 2026 is a Tuesday
        const weeks = monthGrid(2026, 11);
        expect(weeks[0]).toEqual([null, "2026-12-01", "2026-12-02", "2026-12-03", "2026-12-04", "2026-12-05", "2026-12-06"]);
        expect(weeks.every(w => w.length === 7)).toBe(true);
        expect(weeks.flat().filter(d => d !== null)).toHaveLength(31);
    });

    test("finds everyone on holiday on a day, including first and last day", () => {
        const entries: HolidayCalendarEntryDTO[] = [
            { username: "anna", startDate: "2026-12-07", endDate: "2026-12-11", status: "approved", isMine: false },
            { username: "bo", startDate: "2026-12-11", endDate: "2026-12-11", status: "approved", isMine: true },
        ];
        expect(entriesOn(entries, "2026-12-07").map(e => e.username)).toEqual(["anna"]);
        expect(entriesOn(entries, "2026-12-11").map(e => e.username)).toEqual(["anna", "bo"]);
        expect(entriesOn(entries, "2026-12-12")).toHaveLength(0);
    });
});