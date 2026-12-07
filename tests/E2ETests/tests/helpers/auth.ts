import { Page } from "@playwright/test";

export async function login(page: Page) {
    await page.goto("/");

    await page.getByLabel("Brugernavn").fill(process.env.E2E_EMPLOYEE_USERNAME!);

    await page.getByLabel("Adgangskode").fill(process.env.E2E_EMPLOYEE_PASSWORD!);

    await page.getByRole("button", { name: "Log ind" }).click();
}