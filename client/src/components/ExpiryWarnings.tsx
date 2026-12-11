import { TriangleAlert } from "lucide-react";
import type { HolidayAccountDTO } from "@/api/Api";
import { expiringAccounts, expiryWarningText, isUrgent } from "@/holiday/expiry";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";

// Shown at the top of "Min ferie" when hours must be used soon. Red when a deadline is 30 days away or less.
export function ExpiryWarnings({ accounts }: { accounts: HolidayAccountDTO[] }) {
  const expiring = expiringAccounts(accounts);
  if (expiring.length === 0) return null;

  return (
    <Alert variant={expiring.some(isUrgent) ? "destructive" : "default"}>
      <TriangleAlert />
      <AlertTitle>Du har ferie, der snart udløber</AlertTitle>
      <AlertDescription>
        <ul className="list-disc space-y-1 pl-4">
          {expiring.map(a => (
            <li key={a.id}>{expiryWarningText(a)}</li>
          ))}
        </ul>
        <p className="mt-2">
          Timer, der ikke er holdt inden fristen, går tabt. Godkendt ferie er trukket fra, ferie der venter på svar er
          ikke.
        </p>
      </AlertDescription>
    </Alert>
  );
}
