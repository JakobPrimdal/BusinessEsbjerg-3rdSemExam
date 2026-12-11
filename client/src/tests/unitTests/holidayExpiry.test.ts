import { describe, expect, test } from "bun:test";
import type { HolidayAccountDTO } from "@/api/Api";
import { WEEK_6, WEEKS_1_5 } from "@/holiday/balance";
import { daysLeftLabel, expiringAccounts, expiryWarningText, isUrgent, nextExpiry } from "@/holiday/expiry";

const TODAY = "2026-12-11";

// Holiday year 2025/26 (weeks 1-5): can be used until 31 December 2026, 20 days from TODAY
const endingThisYear: HolidayAccountDTO = {
    id: "a",
    holidayType: WEEKS_1_5,
    status: "open",
    earningStart: "2025-09-01",
    usageStart: "2025-09-01",
    usageEnd: "2026-12-31",
    balanceHours: 22.2,
    daysUntilExpiry: 20,
    expiresSoon: true
};

// Holiday year 2026/27: can be used until 31 December 2027
const endingNextYear: HolidayAccountDTO = {
    id: "b",
    holidayType: WEEKS_1_5,
    status: "open",
    earningStart: "2026-09-01",
    usageStart: "2026-09-01",
    usageEnd: "2027-12-31",
    balanceHours: 30,
    daysUntilExpiry: 385,
    expiresSoon: false
};

// Week 6 earned in 2025: can be used until 30 April 2027, 140 days from TODAY
const week6: HolidayAccountDTO = {
    id: "c",
    holidayType: WEEK_6,
    status: "open",
    earningStart: "2025-01-01",
    usageStart: "2026-05-01",
    usageEnd: "2027-04-30",
    balanceHours: 12.33,
    daysUntilExpiry: 140,
    expiresSoon: false
};

describe("Holiday expiry", () => {

    test("Only lists accounts the backend flagged, nearest deadline first", () => {
        const laterButFlagged = { ...week6, id: "d", usageEnd: "2027-02-28", daysUntilExpiry: 79, expiresSoon: true };

        const result = expiringAccounts([laterButFlagged, endingNextYear, endingThisYear]);

        expect(result.map(a => a.id)).toEqual(["a", "d"]);
    });

    test("Is urgent at 30 days or less", () => {
        expect(isUrgent({ daysUntilExpiry: 30 })).toBe(true);
        expect(isUrgent({ daysUntilExpiry: 31 })).toBe(false);
    });

    test("Writes how many days are left in Danish", () => {
        expect(daysLeftLabel(0)).toBe("i dag");
        expect(daysLeftLabel(1)).toBe("i morgen");
        expect(daysLeftLabel(20)).toBe("om 20 dage");
    });

    test("Finds the usable hours that run out first", () => {
        expect(nextExpiry([endingNextYear, endingThisYear, week6], WEEKS_1_5, TODAY)).toEqual({
            date: "2026-12-31",
            hours: 22.2
        });
        expect(nextExpiry([endingNextYear, endingThisYear, week6], WEEK_6, TODAY)).toEqual({
            date: "2027-04-30",
            hours: 12.33
        });
    });

    test("Ignores used up, closed and not yet usable accounts", () => {
        const usedUp = { ...endingThisYear, balanceHours: 0 };
        const closed = { ...endingThisYear, status: "closed" };
        const notYetUsable = { ...week6, usageStart: "2027-05-01", usageEnd: "2028-04-30" };

        expect(nextExpiry([usedUp, closed], WEEKS_1_5, TODAY)).toBeNull();
        expect(nextExpiry([notYetUsable], WEEK_6, TODAY)).toBeNull();
    });

    test("Warning says how much, from which account, and by when", () => {
        const text = expiryWarningText(endingThisYear);

        expect(text).toContain("Ferieår 2025/26");
        expect(text).toContain("22,2 timer");
        expect(text).toContain("31. december 2026");
        expect(text).toContain("om 20 dage");
    });

});
