import { describe, expect, test } from "bun:test";
import {
    errorMessage,
    httpStatus,
    ruleSetErrorMessage,
    closedDayErrorMessage,
    holidayErrorMessage,
    transferErrorMessage,
} from "@/api/errors";

function createError(status: number, detail?: string) {
    return {
        status,
        error: {
            detail,
        },
    };
}

describe("API error handling", () => {
    test("translates known authentication errors", () => {
        expect(
            errorMessage(createError(401, "Invalid username or password"))
        ).toBe("Forkert brugernavn eller adgangskode");
    });

    test("returns the correct message for unauthorized and forbidden errors", () => {
        expect(errorMessage(createError(401))).toBe(
            "Din session er udløbet. Log ind igen."
        );

        expect(errorMessage(createError(403))).toBe(
            "Du har ikke adgang til dette"
        );
    });

    test("returns the backend validation detail for unknown rule set errors", () => {
        const detail = "Some new validation error.";

        expect(ruleSetErrorMessage(createError(400, detail))).toBe(detail);
    });

    test("translates known closed day validation errors", () => {
        expect(
            closedDayErrorMessage(
                createError(400, "Name is required.")
            )
        ).toBe("Navn er påkrævet");
    });

    test("returns holiday validation details for bad requests and not found errors", () => {
        const detail = "Holiday request is invalid";

        expect(holidayErrorMessage(createError(400, detail))).toBe(detail);
        expect(holidayErrorMessage(createError(404, detail))).toBe(detail);
    });

    test("translates known holiday transfer errors", () => {
        expect(
            transferErrorMessage(
                createError(400, "Only the 5th and 6th weeks of holiday can be transferred")
            )
        ).toBe("Kun 5. og 6. ferieuge kan overføres");
    });

    test("returns a specific message when the server cannot be reached", () => {
        expect(errorMessage(new TypeError("Failed to fetch"))).toBe(
            "Kunne ikke kontakte serveren"
        );
    });
});

describe("HTTP status", () => {
    test("returns undefined when the error has no status", () => {
        expect(httpStatus({})).toBeUndefined();
    });
});

test("shows the backend detail for bad requests", () => {
    expect(errorMessage(createError(400, "Ferien kan ikke starte i fortiden")))
        .toBe("Ferien kan ikke starte i fortiden");
});
