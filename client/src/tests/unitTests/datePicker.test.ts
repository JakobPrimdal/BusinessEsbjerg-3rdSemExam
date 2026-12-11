import { describe, expect, test } from "bun:test";
import { fromIsoDate, outsideRange, toIsoDate } from "@/components/DatePicker";

describe("Date picker dates", () => {

    test("Reads an API date as that day in local time", () => {
        const date = fromIsoDate("2027-05-01");

        expect(date.getFullYear()).toBe(2027);
        expect(date.getMonth()).toBe(4); // months count from 0
        expect(date.getDate()).toBe(1);
    });

    test("Writes a picked day in the API's format with leading zeros", () => {
        expect(toIsoDate(new Date(2027, 0, 5))).toBe("2027-01-05");
    });

    test("Gives back the same date after a round trip", () => {
        expect(toIsoDate(fromIsoDate("2026-12-31"))).toBe("2026-12-31");
    });

    test("Blocks days before min and after max", () => {
        expect(outsideRange("2026-12-11", "2027-04-30")).toEqual([
            { before: new Date(2026, 11, 11) },
            { after: new Date(2027, 3, 30) }
        ]);
    });

    test("Blocks nothing without min and max", () => {
        expect(outsideRange()).toEqual([]);
        expect(outsideRange(undefined, "2027-04-30")).toEqual([{ after: new Date(2027, 3, 30) }]);
    });

});
