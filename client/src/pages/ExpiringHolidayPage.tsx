import { useEffect, useState } from "react";
import type { ExpiringHolidayDTO } from "@/api/Api";
import { api } from "@/api/client";
import { holidayErrorMessage } from "@/api/errors";
import { formatDate, formatHours, typeLabel } from "@/holiday/balance";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

export function ExpiringHolidayPage() {
    const [rows, setRows] = useState<ExpiringHolidayDTO[] | null>(null);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        api.holiday
            .holidayGetExpiringHoliday()
            .then(res => setRows(res.data))
            .catch(err => setError(holidayErrorMessage(err)));
    }, []);

    return (
        <div className="w-full max-w-5xl space-y-6">
            <div>
                <h1 className="text-2xl font-semibold">Udløber snart</h1>
                <p className="text-muted-foreground">
                    Ferietimer, der skal afholdes inden for de næste 3 måneder (senest 31. december for ferie og 30. april
                    for 6. ferieuge). Timer, der ikke er afholdt inden fristen, udløber. Godkendt ferie er allerede trukket fra.
                </p>
            </div>

            {error && (
                <Alert variant="destructive">
                    <AlertDescription>{error}</AlertDescription>
                </Alert>
            )}

            {!rows && !error && <p className="text-muted-foreground">Henter ferie, der udløber snart…</p>}

            {rows && rows.length === 0 && (
                <Card>
                    <CardContent className="text-muted-foreground">Ingen ferie udløber inden for de næste 3 måneder.</CardContent>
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
                                    <TableHead>Frist</TableHead>
                                    <TableHead>Dage tilbage</TableHead>
                                    <TableHead className="text-right">Timer tilbage</TableHead>
                                </TableRow>
                            </TableHeader>
                            <TableBody>
                                {rows.map((r, i) => (
                                    <TableRow key={i}>
                                        <TableCell className="font-medium">{r.username}</TableCell>
                                        <TableCell>{typeLabel(r.holidayType ?? "")}</TableCell>
                                        <TableCell>{formatDate(r.deadline)}</TableCell>
                                        <TableCell>
                                          
                                            <Badge variant={(r.daysLeft ?? 0) <= 30 ? "destructive" : "secondary"}>
                                                {r.daysLeft} dage
                                            </Badge>
                                        </TableCell>
                                        <TableCell className="text-right">{formatHours(r.hoursLeft ?? 0)}</TableCell>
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