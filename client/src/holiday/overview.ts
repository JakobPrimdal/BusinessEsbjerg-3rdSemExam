import type { EmployeeBalanceDTO } from "@/api/Api";

// 2025 -> "2025/26", the holiday year that starts 1 September 2025
export function holidayYearLabel(year: number): string {
  return `${year}/${String((year + 1) % 100).padStart(2, "0")}`;
}

// Search on the employee's name, not case sensitive. An empty search shows everyone.
export function filterByName(employees: EmployeeBalanceDTO[], search: string): EmployeeBalanceDTO[] {
  const query = search.trim().toLocaleLowerCase("da-DK");
  if (!query) return employees;
  return employees.filter(e => (e.username ?? "").toLocaleLowerCase("da-DK").includes(query));
}

// "12 medarbejdere", or "3 af 12 medarbejdere" while searching
export function employeeCountLabel(shown: number, total: number): string {
  const noun = total === 1 ? "medarbejder" : "medarbejdere";
  return shown === total ? `${total} ${noun}` : `${shown} af ${total} ${noun}`;
}
