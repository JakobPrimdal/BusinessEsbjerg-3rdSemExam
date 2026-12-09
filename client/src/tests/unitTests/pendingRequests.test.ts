import { describe, expect, test } from "bun:test";
import {
    formatSentDate,
    loadView,
    parseUtc,
    pendingCountLabel,
    saveView,
    waitingDays,
    waitingLabel,
} from "@/holiday/pending";

describe("Pending requests: time from the API", () => {
    test("a time without a zone is read as UTC", () => {
        expect(parseUtc("2026-11-10T23:30:00").toISOString()).toBe("2026-11-10T23:30:00.000Z");
    });

    test("a time with a zone is read as it is", () => {
        expect(parseUtc("2026-11-10T23:30:00Z").toISOString()).toBe("2026-11-10T23:30:00.000Z");
        expect(parseUtc("2026-11-11T00:30:00+01:00").toISOString()).toBe("2026-11-10T23:30:00.000Z");
    });

    test("the sent date is the local date", () => {
        const utc = "2026-11-10T23:30:00";
        const local = parseUtc(utc);
        const expectedDay = local.getDate();   // 11 in Danish time, 10 in UTC

        expect(formatSentDate(utc)).toContain(`${expectedDay}.`);
        expect(formatSentDate(null)).toBe("-");
    });
});

describe("Pending requests: waiting time", () => {
    const now = new Date(2026, 10, 16, 9, 0);   // 16 November 2026, 09:00 local time

    test("counts whole days since the request was sent", () => {
        const sixDaysAgo = new Date(2026, 10, 10, 15, 0).toISOString();
        expect(waitingDays(sixDaysAgo, now)).toBe(6);
    });

    test("sent earlier today is 0 days", () => {
        const thisMorning = new Date(2026, 10, 16, 7, 0).toISOString();
        expect(waitingDays(thisMorning, now)).toBe(0);
    });

    test("labels in Danish", () => {
        expect(waitingLabel(0)).toBe("Sendt i dag");
        expect(waitingLabel(1)).toBe("Venter 1 dag");
        expect(waitingLabel(6)).toBe("Venter 6 dage");
    });
});

describe("Pending requests: count", () => {
    test("labels in Danish", () => {
        expect(pendingCountLabel(0)).toBe("Ingen anmodninger venter");
        expect(pendingCountLabel(1)).toBe("1 anmodning venter");
        expect(pendingCountLabel(3)).toBe("3 anmodninger venter");
    });
});

describe("Pending requests: table or list", () => {
    function fakeStorage(start?: string) {
        let value = start ?? null;
        return {
            getItem: () => value,
            setItem: (_key: string, v: string) => {
                value = v;
            },
        };
    }

    test("the table is the default", () => {
        expect(loadView(fakeStorage())).toBe("table");
        expect(loadView(fakeStorage("something else"))).toBe("table");
        expect(loadView(undefined)).toBe("table");
    });

    test("the last choice is remembered", () => {
        const storage = fakeStorage();
        saveView("list", storage);
        expect(loadView(storage)).toBe("list");
    });
});