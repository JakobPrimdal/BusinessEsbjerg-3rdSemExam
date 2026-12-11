import { useEffect, useState } from "react";
import { Search } from "lucide-react";
import { cn } from "cn";
import type { BalanceOverviewDTO, HolidayLedgerDTO } from "@/api/Api";
import { api } from "@/api/client";
import { holidayErrorMessage } from "@/api/errors";
import { WEEK_6, WEEKS_1_5, formatHours, typeLabel } from "@/holiday/balance";
import { employeeCountLabel, filterByName, holidayYearLabel } from "@/holiday/overview";
import { PageAlerts } from "@/components/PageAlerts";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

export function EmployeeBalancesPage() {
    const [year, setYear] = useState<number | null>(null); // null = the current holiday year, the backend picks it
    const [overview, setOverview] = useState<BalanceOverviewDTO | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [search, setSearch] = useState("");

    useEffect(() => {
        let cancelled = false; // ignore the answer if another year was picked before it arrived
        setError(null);
        api.holiday
            .holidayGetBalanceOverview(year === null ? {} : { year })
            .then(res => {
                if (!cancelled) setOverview(res.data);
            })
            .catch(err => {
                if (!cancelled) setError(holidayErrorMessage(err));
            });
        return () => {
            cancelled = true;
        };
    }, [year]);

    const employees = overview?.employees ?? [];
    const shown = filterByName(employees, search);
    const shownYear = overview?.year ?? 0;

    return (
        <div className="w-full max-w-5xl space-y-6">
            <div>
                <h1 className="text-2xl font-semibold">Saldi</h1>
                <p className="text-muted-foreground">
                    Alle medarbejderes ferie for ét ferieår. Ferie (uge 1-5) optjenes fra 1. september, 6. ferieuge i
                    kalenderåret. Tilbage er pr. i dag, og godkendt ferie er trukket fra.
                </p>
            </div>

            <PageAlerts error={error} />

            <Card>
                <CardContent className="flex flex-wrap items-end gap-4">
                    <div className="grid gap-2">
                        <Label htmlFor="balance-search">Søg</Label>
                        <div className="relative">
                            <Search className="absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
                            <Input
                                id="balance-search"
                                className="w-64 pl-8"
                                placeholder="Navn på medarbejder"
                                value={search}
                                onChange={e => setSearch(e.target.value)}
                            />
                        </div>
                    </div>
                    <div className="grid gap-2">
                        <Label htmlFor="balance-year">Ferieår</Label>
                        <Select
                            value={overview ? String(shownYear) : ""}
                            onValueChange={v => setYear(Number(v))}
                            disabled={!overview}
                        >
                            <SelectTrigger id="balance-year" className="w-40">
                                <SelectValue placeholder="Henter..." />
                            </SelectTrigger>
                            <SelectContent>
                                {(overview?.years ?? []).map(y => (
                                    <SelectItem key={y} value={String(y)}>
                                        {holidayYearLabel(y)}
                                    </SelectItem>
                                ))}
                            </SelectContent>
                        </Select>
                    </div>
                </CardContent>
            </Card>

            {!overview && !error && <p className="text-muted-foreground">Henter saldi...</p>}

            {overview && (
                <Card>
                    <CardContent className="space-y-4">
                        <p className="text-sm font-medium">{employeeCountLabel(shown.length, employees.length)}</p>

                        {shown.length === 0 ? (
                            <p className="text-sm text-muted-foreground">
                                {employees.length === 0 ? "Der er ingen medarbejdere." : "Ingen medarbejdere matcher søgningen."}
                            </p>
                        ) : (
                            <Table>
                                <TableHeader>
                                    <TableRow>
                                        <TableHead rowSpan={2}>Medarbejder</TableHead>
                                        <TableHead colSpan={2} className="text-center">
                                            {typeLabel(WEEKS_1_5)}, ferieår {holidayYearLabel(shownYear)}
                                        </TableHead>
                                        <TableHead colSpan={2} className="text-center">
                                            {typeLabel(WEEK_6)}, optjent i {shownYear}
                                        </TableHead>
                                    </TableRow>
                                    <TableRow>
                                        <TableHead className="text-right">Optjent</TableHead>
                                        <TableHead className="text-right">Tilbage</TableHead>
                                        <TableHead className="text-right">Optjent</TableHead>
                                        <TableHead className="text-right">Tilbage</TableHead>
                                    </TableRow>
                                </TableHeader>
                                <TableBody>
                                    {shown.map(e => (
                                        <TableRow key={e.userId}>
                                            <TableCell className="font-medium">
                                                <span className="flex items-center gap-2">
                                                    {e.username}
                                                    {!e.isActive && <Badge variant="outline">Deaktiveret</Badge>}
                                                </span>
                                            </TableCell>
                                            <LedgerCells ledger={e.weeks1To5} />
                                            <LedgerCells ledger={e.week6} />
                                        </TableRow>
                                    ))}
                                </TableBody>
                            </Table>
                        )}
                    </CardContent>
                </Card>
            )}
        </div>
    );
}

// Earned and left for one ledger. Nothing left is grey, a negative balance (holiday in advance) is red.
function LedgerCells({ ledger }: { ledger?: HolidayLedgerDTO }) {
    const left = ledger?.hoursLeft ?? 0;
    return (
        <>
            <TableCell className="text-right text-muted-foreground">{formatHours(ledger?.earnedHours ?? 0)}</TableCell>
            <TableCell
                className={cn(
                    "text-right font-medium",
                    left === 0 && "text-muted-foreground",
                    left < 0 && "text-destructive"
                )}
            >
                {formatHours(left)}
            </TableCell>
        </>
    );
}
