import { useEffect, useState } from "react";
import type { ExpiredHolidayDTO } from "@/api/Api";
import { api } from "@/api/client";
import { holidayErrorMessage } from "@/api/errors";
import { formatDate, formatHours, typeLabel } from "@/holiday/balance";
import { PageAlerts } from "@/components/PageAlerts";  
import { Card, CardContent } from "@/components/ui/card";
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
        <div className="w-full max-w-5xl space-y-6">
            <div>
                <h1 className="text-2xl font-semibold">Udløbet ferie</h1>
                <p className="text-muted-foreground">
                    Ferietimer, der ikke blev afholdt inden afholdelsesperiodens slutning (31. december for ferie, 30. april
                    for 6. ferieuge). Lønsystemet står for udbetalingen.
                </p>
            </div>
            
            <PageAlerts error={error} />

            {!rows && !error && <p className="text-muted-foreground">Henter udløbet ferie…</p>}

            {rows && rows.length === 0 && (
                <Card>
                    <CardContent className="text-muted-foreground">Ingen ferie er udløbet endnu.</CardContent>
                </Card>
            )}

            {rows && rows.length > 0 && (
                <Card>
                    <CardContent>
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
                                {rows.map(r => (
                                    <TableRow key={`${r.username}-${r.holidayType}-${r.usageStart}`}>
                                        {/* CHANGED: the TableRow key above is now stable instead of the array index */}
                                        <TableCell className="font-medium">{r.username}</TableCell>
                                        <TableCell>{typeLabel(r.holidayType ?? "")}</TableCell>
                                        <TableCell>
                                            {formatDate(r.usageStart)} – {formatDate(r.usageEnd)}
                                        </TableCell>
                                        <TableCell className="text-right">{formatHours(r.hours ?? 0)}</TableCell>
                                    </TableRow>
                                ))}
                            </TableBody>
                        </Table>
                    </CardContent>
                </Card>
            )}
        </div>
    );
}