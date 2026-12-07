import { describe, expect, test } from "bun:test";
import {
    currentOf,
    validateTimes,
    weeklyHoursOf,
    timesOf,
    type WeekTimes
} from "@/admin/users";
import type { WorkHourDTO } from "@/api/Api";

describe("Work schedule calculations", () => {

    test("Returns the current active schedule", () => {
        const schedules = [
            { validFrom: "2027-01-01", isActive: true, id: "future" },
            { validFrom: "2026-01-01", isActive: true, id: "current" },
            { validFrom: "2025-01-01", isActive: false, id: "inactive" }
        ];

        const result = currentOf(schedules, "2026-12-07");

        expect(result?.id).toBe("current");
    });

    test("Accepts valid working hours and days off", () => {
        const times: WeekTimes = {
            mon: { start: "08:00", end: "15:24" },
            tue: { start: "08:00", end: "15:24" },
            wed: { start: "", end: "" },
            thu: { start: "08:00", end: "15:24" },
            fri: { start: "08:00", end: "15:24" }
        };

        expect(validateTimes(times)).toBeNull();
    });

    test("Rejects a missing start or end time", () => {
        const times: WeekTimes = {
            mon: { start: "08:00", end: "" },
            tue: { start: "", end: "" },
            wed: { start: "", end: "" },
            thu: { start: "", end: "" },
            fri: { start: "", end: "" }
        };

        expect(validateTimes(times)).not.toBeNull();
    });

    test("Rejects an end time equal to or earlier than the start time", () => {
        const times: WeekTimes = {
            mon: { start: "15:00", end: "15:00" },
            tue: { start: "", end: "" },
            wed: { start: "", end: "" },
            thu: { start: "", end: "" },
            fri: { start: "", end: "" }
        };

        expect(validateTimes(times)).not.toBeNull();

        times.mon = { start: "16:00", end: "15:00" };

        expect(validateTimes(times)).not.toBeNull();
    });

    test("Calculates 37 weekly working hours correctly", () => {
        const times: WeekTimes = {
            mon: { start: "08:00", end: "15:24" },
            tue: { start: "08:00", end: "15:24" },
            wed: { start: "08:00", end: "15:24" },
            thu: { start: "08:00", end: "15:24" },
            fri: { start: "08:00", end: "15:24" }
        };

        expect(weeklyHoursOf(times)).toBe(37);
    });

    test("Returns default or existing schedule times", () => {
        const defaults = timesOf();

        expect(defaults.mon).toEqual({
            start: "08:00",
            end: "15:24"
        });

        const existingSchedule: WorkHourDTO = {
            mon: { start: "09:00", end: "16:00" },
            tue: { start: "08:00", end: "15:00" }
        };

        const result = timesOf(existingSchedule);

        expect(result.mon).toEqual({
            start: "09:00",
            end: "16:00"
        });

        expect(result.tue).toEqual({
            start: "08:00",
            end: "15:00"
        });

        expect(result.wed).toEqual({
            start: "",
            end: ""
        });
    });

});
