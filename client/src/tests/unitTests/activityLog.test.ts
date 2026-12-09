import { describe, expect, test } from "bun:test";
import {
    ALL_USERS,
    actionLabel,
    isSystem,
    isValidRange,
    buildLogQuery,
    pageRange
} from "@/activity/activityLog";
import type { ActivityLogDTO } from "@/api/Api";

describe("Activity log", () => {

    test("Translates known action codes and preserves unknown codes", () => {
        expect(actionLabel("holiday.approved")).toBe("Ferie godkendt");
        expect(actionLabel("workhours.toggled"))
            .toBe("Arbejdstid aktiveret/deaktiveret");

        expect(actionLabel("unknown.action")).toBe("unknown.action");
        expect(actionLabel(undefined)).toBe("-");
        expect(actionLabel("")).toBe("-");
    });

    test("Identifies system-generated activity log entries", () => {
        const systemEntry = {
            userId: undefined
        } as ActivityLogDTO;

        const userEntry = {
            userId: "user-123"
        } as ActivityLogDTO;

        expect(isSystem(systemEntry)).toBe(true);
        expect(isSystem(userEntry)).toBe(false);
    });

    test("Validates date ranges correctly", () => {
        expect(isValidRange("2026-01-01", "2026-12-31")).toBe(true);
        expect(isValidRange("2026-06-15", "2026-06-15")).toBe(true);

        expect(isValidRange("2026-12-31", "2026-01-01")).toBe(false);

        expect(isValidRange("", "2026-12-31")).toBe(true);
        expect(isValidRange("2026-01-01", "")).toBe(true);
        expect(isValidRange("", "")).toBe(true);
    });

    test("Builds query parameters with filters and includes the entire end date", () => {
        const result = buildLogQuery(
            "user-123",
            "2026-11-25",
            "2026-11-30",
            2
        );

        expect(result).toEqual({
            userId: "user-123",
            from: new Date(2026, 10, 25).toISOString(),
            to: new Date(2026, 11, 1).toISOString(),
            page: 2
        });

        const unfilteredResult = buildLogQuery(
            ALL_USERS,
            "",
            "",
            1
        );

        expect(unfilteredResult).toEqual({
            userId: undefined,
            from: undefined,
            to: undefined,
            page: 1
        });
    });

    test("Calculates pagination ranges correctly", () => {
        expect(pageRange(1, 50, 123)).toEqual({
            first: 1,
            last: 50
        });

        expect(pageRange(2, 50, 123)).toEqual({
            first: 51,
            last: 100
        });

        expect(pageRange(3, 50, 123)).toEqual({
            first: 101,
            last: 123
        });

        expect(pageRange(1, 50, 0)).toEqual({
            first: 0,
            last: 0
        });
    });

});
