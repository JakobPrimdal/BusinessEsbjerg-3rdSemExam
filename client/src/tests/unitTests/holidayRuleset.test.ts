import { describe, expect, test } from "bun:test";
import {
    emptyForm,
    valuesFromRuleSet,
    toRequestBody,
    validateForm,
    ruleSetStatus,
    NUM_KEYS,
    type RuleSetForm
} from "@/holiday/ruleset";
import type { HolidayRuleSetResponseDTO } from "@/api/Api";

function createValidForm(): RuleSetForm {
    const form = emptyForm();

    form.validFrom = "2026-01-01";

    for (const key of NUM_KEYS) {
        form.values[key] = "1";
    }

    form.values.weeks1To5EarningRate = "0.5";
    form.values.week6EarningRate = "0.5";

    return form;
}

describe("Holiday rule set validation", () => {

    test("Creates an empty rule set form with correct defaults", () => {
        const form = emptyForm();

        expect(form.validFrom).toBe("");
        expect(form.isActive).toBe(true);
        expect(form.holidayTransferEnabled).toBe(false);

        for (const key of NUM_KEYS) {
            expect(form.values[key]).toBe("");
        }
    });

    test("Converts rule set values to strings", () => {
        const ruleSet: HolidayRuleSetResponseDTO = {
            weeks1To5EarningRate: 0.5,
            week6EarningRate: 0.5,
            maximumTransferDays: 5
        };

        const result = valuesFromRuleSet(ruleSet);

        expect(result.weeks1To5EarningRate).toBe("0.5");
        expect(result.week6EarningRate).toBe("0.5");
        expect(result.maximumTransferDays).toBe("5");
        expect(result.sickWaitingDays).toBe("0");
    });

    test("Converts form values into a request body", () => {
        const form = createValidForm();

        form.validFrom = "2027-01-01";
        form.isActive = false;
        form.holidayTransferEnabled = true;
        form.values.weeks1To5EarningRate = "0.75";
        form.values.maximumTransferDays = "10";

        const result = toRequestBody(form);

        expect(result.validFrom).toBe("2027-01-01");
        expect(result.isActive).toBe(false);
        expect(result.holidayTransferEnabled).toBe(true);
        expect(result.weeks1To5EarningRate).toBe(0.75);
        expect(result.maximumTransferDays).toBe(10);
    });

    test("Rejects a missing valid-from date", () => {
        const form = createValidForm();

        form.validFrom = "";

        expect(validateForm(form)).toBe("Vælg en gyldig fra-dato");
    });

    test("Validates decimal and integer fields correctly", () => {
        const form = createValidForm();

        expect(validateForm(form)).toBeNull();

        form.values.weeks1To5EarningRate = "0.75";

        expect(validateForm(form)).toBeNull();

        form.values.maximumTransferDays = "1.5";

        expect(validateForm(form)).toBe(
            "Maks. overførselsdage skal være et helt tal"
        );

        form.values.maximumTransferDays = "";

        expect(validateForm(form)).toBe(
            "Udfyld Maks. overførselsdage med et tal"
        );
    });

    test("Identifies current, future, historical and inactive rule sets", () => {
        const currentRuleSet: HolidayRuleSetResponseDTO = {
            id: "current",
            validFrom: "2026-01-01",
            isActive: true
        };

        const futureRuleSet: HolidayRuleSetResponseDTO = {
            id: "future",
            validFrom: "2027-01-01",
            isActive: true
        };

        const historicalRuleSet: HolidayRuleSetResponseDTO = {
            id: "historical",
            validFrom: "2025-01-01",
            isActive: true
        };

        const inactiveRuleSet: HolidayRuleSetResponseDTO = {
            id: "inactive",
            validFrom: "2025-01-01",
            isActive: false
        };

        expect(ruleSetStatus(currentRuleSet, "current", "2026-12-07"))
            .toBe("current");

        expect(ruleSetStatus(futureRuleSet, "current", "2026-12-07"))
            .toBe("future");

        expect(ruleSetStatus(historicalRuleSet, "current", "2026-12-07"))
            .toBe("historical");

        expect(ruleSetStatus(inactiveRuleSet, "current", "2026-12-07"))
            .toBe("inactive");
    });

});
