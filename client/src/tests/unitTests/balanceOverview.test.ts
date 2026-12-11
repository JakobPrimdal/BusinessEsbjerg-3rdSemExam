import { describe, expect, test } from "bun:test";
import type { EmployeeBalanceDTO } from "@/api/Api";
import { employeeCountLabel, filterByName, holidayYearLabel } from "@/holiday/overview";

const employees: EmployeeBalanceDTO[] = [
    { userId: "1", username: "Anna Jensen" },
    { userId: "2", username: "Bo Hansen" },
    { userId: "3", username: "Søren Ø" }
];

describe("Balance overview", () => {

    test("Names the holiday year by its two calendar years", () => {
        expect(holidayYearLabel(2025)).toBe("2025/26");
        expect(holidayYearLabel(2099)).toBe("2099/00");
    });

    test("Search ignores case and spaces around the text", () => {
        expect(filterByName(employees, "  anna ").map(e => e.userId)).toEqual(["1"]);
        expect(filterByName(employees, "HANSEN").map(e => e.userId)).toEqual(["2"]);
    });

    test("Search works with Danish letters", () => {
        expect(filterByName(employees, "søren").map(e => e.userId)).toEqual(["3"]);
    });

    test("Empty search shows everyone, no match shows no one", () => {
        expect(filterByName(employees, "")).toHaveLength(3);
        expect(filterByName(employees, "xyz")).toHaveLength(0);
    });

    test("Count says how many are shown while searching", () => {
        expect(employeeCountLabel(12, 12)).toBe("12 medarbejdere");
        expect(employeeCountLabel(3, 12)).toBe("3 af 12 medarbejdere");
        expect(employeeCountLabel(1, 1)).toBe("1 medarbejder");
    });

});
