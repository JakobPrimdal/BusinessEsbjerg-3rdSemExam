/*
  The same red-error and green-success alerts to use on almost every page.
 */
import { Alert, AlertDescription } from "@/components/ui/alert";

type Props = {
    error?: string | null;
    message?: string | null;
    className?: string;
};

export function PageAlerts({ error, message, className }: Props) {
    return (
        <>
            {error && (
                <Alert variant="destructive" className={className}>
                    <AlertDescription>{error}</AlertDescription>
                </Alert>
            )}
            {message && (
                <Alert className={className}>
                    <AlertDescription>{message}</AlertDescription>
                </Alert>
            )}
        </>
    );
}