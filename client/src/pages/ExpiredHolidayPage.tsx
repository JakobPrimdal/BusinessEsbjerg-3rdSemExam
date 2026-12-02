import { useEffect, useState } from "react";
import type { ExpiredHolidayDTO } from "@/api/Api";
import { api } from "@/api/client";
import { holidayErrorMessage } from "@/api/errors";
import { formatDate, formatHours, typeLabel } from "@/holiday/balance";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

export function ExpiredHolidayPage() {
    const [rows, setRows] = useState<ExpiredHolidayDTO[] | null>(null);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        api.holiday
            .holidayGetExpiredHoliday()
            .then(res => setRows(res.data))
            .catch(err => setError(holidayErrorMessage(err)));
    }, []);

    return (
        <Card className="w-full max-w-5xl">
            <CardHeader>
                <CardTitle>Udløbet ferie</CardTitle>
                <CardDescription>
                    Ferietimer, der ikke blev afholdt inden afholdelsesperiodens slutning. Lønsystemet står for udbetalingen.
                </CardDescription>
            </CardHeader>
            <CardContent className="grid gap-4">
                {error && (
                    <Alert variant="destructive">
                        <AlertDescription>{error}</AlertDescription>
                    </Alert>
                )}

                {rows === null && !error && <p className="text-sm text-muted-foreground">Henter udløbet ferie...</p>}
                {rows?.length === 0 && <p className="text-sm text-muted-foreground">Ingen ferie er udløbet endnu.</p>}

                {rows && rows.length > 0 && (
                    <Table>
                        <TableHeader>
                            <TableRow>
                                <TableHead>Medarbejder</TableHead>
                                <TableHead>Type</TableHead>
                                <TableHead>Afholdelsesperiode</TableHead>
                                <TableHead className="text-right">Udløbne timer</TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {rows.map((r, i) => (
                                <TableRow key={i}>
                                    <TableCell className="font-medium">{r.username}</TableCell>
                                    <TableCell>{typeLabel(r.holidayType ?? "")}</TableCell>
                                    <TableCell>
                                        {formatDate(r.usageStart)} - {formatDate(r.usageEnd)}
                                    </TableCell>
                                    <TableCell className="text-right">{formatHours(r.hours ?? 0)}</TableCell>
                                </TableRow>
                            ))}
                        </TableBody>
                    </Table>
                )}
            </CardContent>
        </Card>
    );
}