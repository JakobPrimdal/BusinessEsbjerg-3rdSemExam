import { describe, expect, test } from "bun:test";
import {
    warningsOf,
    warningTitle,
    submitLabel,
} from "@/holiday/warnings";
import type { HolidayRuleWarningDTO } from "@/api/Api";

describe("holiday warnings", () => {
    test("returns an empty array when warnings are undefined", () => {
        expect(warningsOf(undefined)).toEqual([]);
    });

    test("returns an empty array when warnings are null", () => {
        expect(warningsOf(null)).toEqual([]);
    });

    test("returns the correct warning title based on the count", () => {
        expect(warningTitle(0)).toBe("0 advarsler");
        expect(warningTitle(1)).toBe("1 advarsel");
        expect(warningTitle(3)).toBe("3 advarsler");
    });

    test("returns the correct submit label based on busy state and warnings", () => {
        const noWarnings: HolidayRuleWarningDTO[] = [];
        const warnings = [{} as HolidayRuleWarningDTO];

        expect(submitLabel(false, noWarnings)).toBe("Send anmodning");
        expect(submitLabel(false, warnings)).toBe("Send alligevel");
        expect(submitLabel(true, noWarnings)).toBe("Sender...");
        expect(submitLabel(true, warnings)).toBe("Sender...");
    });
});
