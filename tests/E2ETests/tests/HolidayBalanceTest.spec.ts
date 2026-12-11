import { test, expect } from "@playwright/test";
import { login } from "./helpers/auth";

test.describe("Holiday balance (employee)", () => {
    test.beforeEach(async ({ page }) => {
        await login(page);
        await expect(page.getByRole("heading", {name: "Min ferie"})).toBeVisible();
    });

    test("shows the balance with both holiday types and the individual accounts", async ({ page }) => {
        await expect(page.getByText("Henter saldo")).toBeHidden();
        await expect(page.getByText("Du har ikke optjent ferie endnu")).toHaveCount(0);

        await expect(page.getByText("Ferie (uge 1-5) - kan bruges nu")).toBeVisible();
        await expect(page.getByText("6. ferieuge - kan bruges nu")).toBeVisible();
        await expect(page.getByRole("heading", { name: "Feriekonti" })).toBeVisible();
    });

    test("every holiday account shows its balance and when it can be used", async ({ page }) => {
        await expect(page.getByRole("heading", { name: "Feriekonti" })).toBeVisible();

        await expect(page.getByText("Saldo", { exact: true }).first()).toBeVisible();
        await expect(page.getByText("Kan holdes", { exact: true }).first()).toBeVisible();
        await expect(page.getByText("Optjening pr. måned").first()).toBeVisible();
    });
});