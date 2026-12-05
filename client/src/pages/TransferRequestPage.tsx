import { useEffect, useState, type FormEvent } from "react";
import type { HolidayAccountDTO, HolidayTransferRequestDTO } from "@/api/Api";
import { api } from "@/api/client";
import { transferErrorMessage } from "@/api/errors";
import { WEEKS_1_5, formatDate, formatHours, periodLabel, sortAccounts, todayIso, typeLabel } from "@/holiday/balance";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

const statusLabels: Record<string, string> = {
    pending: "Afventer",
    approved: "Godkendt",
    denied: "Afvist",
};

function statusVariant(status?: string): "default" | "secondary" | "destructive" | "outline" {
    if (status === "approved") return "default";
    if (status === "denied") return "destructive";
    return "secondary";
}

function accountLabel(account: HolidayAccountDTO): string {
    return `${typeLabel(account.holidayType)} · ${periodLabel(account)}`;
}

export function TransferRequestPage() {
    const today = todayIso();
    const [accounts, setAccounts] = useState<HolidayAccountDTO[] | null>(null);
    const [requests, setRequests] = useState<HolidayTransferRequestDTO[] | null>(null);
    const [accountId, setAccountId] = useState("");
    const [hours, setHours] = useState("");
    const [agreementDate, setAgreementDate] = useState("");
    const [reference, setReference] = useState("");
    const [error, setError] = useState<string | null>(null);
    const [message, setMessage] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);

    async function load() {
        try {
            const [balance, mine] = await Promise.all([
                api.holiday.holidayGetMyBalance(),
                api.holidayTransfer.holidayTransferGetMyTransferRequests(),
            ]);
            setAccounts(balance.data.accounts ?? []);
            setRequests(mine.data);
        } catch (err) {
            setError(transferErrorMessage(err));
        }
    }

    useEffect(() => {
        load();
    }, []);

    // Only open accounts with hours left can be transferred from
    const eligible = sortAccounts(accounts ?? []).filter(a => a.status === "open" && (a.balanceHours ?? 0) > 0);
    const selected = eligible.find(a => a.id === accountId);

    const maxDate = selected?.transferDeadline && selected.transferDeadline < today ? selected.transferDeadline : today;
    const minDate = selected?.holidayType === WEEKS_1_5 ? selected.earningEnd : undefined;

    async function onSubmit(e: FormEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);
        setMessage(null);
        setBusy(true);
        try {
            const { data } = await api.holidayTransfer.holidayTransferCreateTransferRequest({
                sourceHolidayAccountId: accountId,
                hours: Number(hours),
                agreementDate,
                writtenAgreementReference: reference.trim(),
            });
            setMessage(`Din anmodning om at overføre ${formatHours(data.hours ?? 0)} er sendt og afventer godkendelse.`);
            setHours("");
            setAgreementDate("");
            setReference("");
            await load();
        } catch (err) {
            setError(transferErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    const canSubmit = !busy && accountId !== "" && Number(hours) > 0 && agreementDate !== "" && reference.trim() !== "";

    return (
        <div className="w-full max-w-3xl space-y-6">
            <Card>
                <CardHeader>
                    <CardTitle>Overfør ferie</CardTitle>
                    <CardDescription>
                        Du kan anmode om at overføre ferie fra 5. og 6. ferieuge til næste ferieperiode, hvis du har en skriftlig aftale
                        med arbejdsgiveren. Den ferieansvarlige skal godkende anmodningen.
                    </CardDescription>
                </CardHeader>
                <CardContent>
                    <form onSubmit={onSubmit} className="grid gap-4">
                        <div className="grid gap-2">
                            <Label htmlFor="transfer-account">Feriekonto</Label>
                            <Select value={accountId} onValueChange={setAccountId}>
                                <SelectTrigger id="transfer-account" className="w-full">
                                    <SelectValue placeholder="Vælg konto" />
                                </SelectTrigger>
                                <SelectContent>
                                    {eligible.map(a => (
                                        <SelectItem key={a.id} value={a.id!}>
                                            {accountLabel(a)} ({formatHours(a.balanceHours ?? 0)})
                                        </SelectItem>
                                    ))}
                                </SelectContent>
                            </Select>
                            {accounts !== null && eligible.length === 0 && (
                                <p className="text-sm text-muted-foreground">Du har ingen åbne feriekonti med timer, der kan overføres.</p>
                            )}
                        </div>

                        <div className="grid grid-cols-2 gap-4">
                            <div className="grid gap-2">
                                <Label htmlFor="transfer-hours">Timer</Label>
                                <Input
                                    id="transfer-hours"
                                    type="number"
                                    min="0.01"
                                    step="0.01"
                                    value={hours}
                                    onChange={e => setHours(e.target.value)}
                                    required
                                />
                            </div>
                            <div className="grid gap-2">
                                <Label htmlFor="transfer-date">Dato for aftalen</Label>
                                <Input
                                    id="transfer-date"
                                    type="date"
                                    min={minDate}
                                    max={maxDate}
                                    value={agreementDate}
                                    onChange={e => setAgreementDate(e.target.value)}
                                    required
                                />
                            </div>
                        </div>
                        {selected && (
                            <p className="text-sm text-muted-foreground">
                                Aftalen skal være indgået senest {formatDate(selected.transferDeadline)}
                                {minDate ? `, og tidligst ${formatDate(minDate)} (når ferieåret er slut)` : ""}.
                            </p>
                        )}

                        <div className="grid gap-2">
                            <Label htmlFor="transfer-reference">Skriftlig aftale</Label>
                            <Input
                                id="transfer-reference"
                                placeholder="Fx e-mail, dokumentnavn eller sagsnummer"
                                maxLength={500}
                                value={reference}
                                onChange={e => setReference(e.target.value)}
                                required
                            />
                        </div>

                        {error && (
                            <Alert variant="destructive">
                                <AlertDescription>{error}</AlertDescription>
                            </Alert>
                        )}
                        {message && (
                            <Alert>
                                <AlertDescription>{message}</AlertDescription>
                            </Alert>
                        )}

                        <Button type="submit" disabled={!canSubmit}>
                            {busy ? "Sender..." : "Send anmodning"}
                        </Button>
                    </form>
                </CardContent>
            </Card>

            <Card>
                <CardHeader>
                    <CardTitle>Mine overførselsanmodninger</CardTitle>
                    <CardDescription>Nyeste først.</CardDescription>
                </CardHeader>
                <CardContent className="grid gap-4">
                    {requests === null && !error && <p className="text-sm text-muted-foreground">Henter anmodninger...</p>}
                    {requests?.length === 0 && <p className="text-sm text-muted-foreground">Du har ingen overførselsanmodninger.</p>}

                    {requests && requests.length > 0 && (
                        <Table>
                            <TableHeader>
                                <TableRow>
                                    <TableHead>Konto</TableHead>
                                    <TableHead className="text-right">Timer</TableHead>
                                    <TableHead>Dato for aftalen</TableHead>
                                    <TableHead>Status</TableHead>
                                    <TableHead>Sendt</TableHead>
                                </TableRow>
                            </TableHeader>
                            <TableBody>
                                {requests.map(r => {
                                    const account = accounts?.find(a => a.id === r.sourceHolidayAccountId);
                                    return (
                                        <TableRow key={r.id}>
                                            <TableCell className="font-medium">{account ? accountLabel(account) : "–"}</TableCell>
                                            <TableCell className="text-right">{formatHours(r.hours ?? 0)}</TableCell>
                                            <TableCell>{formatDate(r.agreementDate)}</TableCell>
                                            <TableCell>
                                                <Badge variant={statusVariant(r.status)}>{statusLabels[r.status ?? ""] ?? r.status}</Badge>
                                                {r.status === "denied" && r.decisionReason && (
                                                    <p className="mt-1 text-sm text-muted-foreground">Begrundelse: {r.decisionReason}</p>
                                                )}
                                            </TableCell>
                                            <TableCell>{formatDate(r.createdAt?.slice(0, 10))}</TableCell>
                                        </TableRow>
                                    );
                                })}
                            </TableBody>
                        </Table>
                    )}
                </CardContent>
            </Card>
        </div>
    );
}