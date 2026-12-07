import { test, expect } from "@playwright/test";
import { login } from "./helpers/auth";

test.describe("Authentication", () => {
    const loginTitle = (page: import("@playwright/test").Page) =>
        page.locator('[data-slot="card-title"]', { hasText: "Log ind" });

    test("should display the login page", async ({ page }) => {
        await page.goto("/");

        await expect(loginTitle(page)).toBeVisible();

        await expect(page.getByLabel("Brugernavn")).toBeVisible();
        await expect(page.getByLabel("Adgangskode")).toBeVisible();

        await expect(page.getByRole("button", { name: "Log ind" })).toBeVisible();
    });

    test("should redirect unauthenticated users to the login page", async ({ page }) => {
        await page.goto("/lukkedage");

        await expect(page).toHaveURL(/\/$/);
        await expect(loginTitle(page)).toBeVisible();
    });

    test("should display an error when login credentials are incorrect", async ({ page }) => {
        await page.goto("/");

        await page.getByLabel("Brugernavn").fill("invalid-user");
        await page.getByLabel("Adgangskode").fill("invalid-password");

        await page.getByRole("button", { name: "Log ind" }).click();

        await expect(page.getByRole("alert")).toHaveText(
            "Forkert brugernavn eller adgangskode"
        );
    });
    
    test("employee can login successfully", async ({ page }) => {
        await login(page);

        await expect(page).not.toHaveURL("/");
    });

    test("employee can logout", async ({ page }) => {
        await login(page);

        await page.getByRole("button", {name: /log ud/i,}).click();

        await expect(page).toHaveURL("/");
    });
});