
import { describe, expect, test } from "bun:test";
import {
    usageState,
    summarize,
    sortAccounts,
    hoursPerDay,
    WEEKS_1_5,
    WEEK_6
} from "@/holiday/balance";
import type { HolidayAccountDTO } from "@/api/Api";

describe("Holiday balance calculations", () => {

    test("Identifies an available holiday account", () => {
        const account: HolidayAccountDTO = {
            status: "open",
            usageStart: "2026-01-01",
            usageEnd: "2027-08-31"
        };

        expect(usageState(account, "2026-12-07")).toBe("now");
    });

    test("Identifies future, expired and closed holiday accounts", () => {
        const futureAccount: HolidayAccountDTO = {
            status: "open",
            usageStart: "2027-01-01",
            usageEnd: "2027-08-31"
        };

        const expiredAccount: HolidayAccountDTO = {
            status: "open",
            usageStart: "2025-01-01",
            usageEnd: "2026-08-31"
        };

        const closedAccount: HolidayAccountDTO = {
            status: "closed",
            usageStart: "2026-01-01",
            usageEnd: "2027-08-31"
        };

        expect(usageState(futureAccount, "2026-12-07")).toBe("later");
        expect(usageState(expiredAccount, "2026-12-07")).toBe("expired");
        expect(usageState(closedAccount, "2026-12-07")).toBe("closed");
    });

    test("Summarizes available and future holiday hours correctly", () => {
        const accounts: HolidayAccountDTO[] = [
            {
                holidayType: WEEKS_1_5,
                status: "open",
                balanceHours: 20,
                usageStart: "2026-01-01",
                usageEnd: "2027-08-31"
            },
            {
                holidayType: WEEKS_1_5,
                status: "open",
                balanceHours: 15,
                usageStart: "2027-01-01",
                usageEnd: "2027-08-31"
            },
            {
                holidayType: WEEKS_1_5,
                status: "open",
                balanceHours: 10,
                usageStart: "2025-01-01",
                usageEnd: "2026-08-31"
            },
            {
                holidayType: WEEK_6,
                status: "open",
                balanceHours: 50,
                usageStart: "2026-01-01",
                usageEnd: "2027-08-31"
            }
        ];

        const result = summarize(accounts, WEEKS_1_5, "2026-12-07");

        expect(result).toEqual({
            availableHours: 20,
            laterHours: 15,
            laterFrom: "2027-01-01"
        });
    });

    test("Sorts holiday accounts by type and earning date", () => {
        const accounts: HolidayAccountDTO[] = [
            {
                holidayType: WEEK_6,
                earningStart: "2026-01-01"
            },
            {
                holidayType: WEEKS_1_5,
                earningStart: "2025-09-01"
            },
            {
                holidayType: WEEKS_1_5,
                earningStart: "2026-09-01"
            }
        ];

        const result = sortAccounts(accounts);

        expect(result.map(account => account.earningStart)).toEqual([
            "2026-09-01",
            "2025-09-01",
            "2026-01-01"
        ]);

        expect(accounts[0]!.holidayType).toBe(WEEK_6);
    });

    test("Calculates hours per day using the newest weekly hours", () => {
        const accounts: HolidayAccountDTO[] = [
            {
                months: [
                    { month: "2026-01-01", weeklyHours: 30 },
                    { month: "2026-02-01", weeklyHours: 35 }
                ]
            },
            {
                months: [
                    { month: "2026-03-01", weeklyHours: 37 }
                ]
            }
        ];

        expect(hoursPerDay(accounts)).toBe(7.4);
    });

    test("Uses default weekly hours when no weekly hours are available", () => {
        const accounts: HolidayAccountDTO[] = [
            {
                months: [
                    { month: "2026-01-01", weeklyHours: null }
                ]
            }
        ];

        expect(hoursPerDay(accounts)).toBe(7.4);
        expect(hoursPerDay([])).toBe(7.4);
    });

});
