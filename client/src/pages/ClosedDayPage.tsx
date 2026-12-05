import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Plus } from "lucide-react";
import { ClosedDayType, UserRole, type ClosedDayResponseDTO } from "@/api/Api";
import { api } from "@/api/client";
import { closedDayErrorMessage } from "@/api/errors";
import { useAuth } from "@/auth/AuthContext";
import { formatDate } from "@/holiday/balance";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

function typeLabel(type?: ClosedDayType): string {
    return type === ClosedDayType.CompanyHoliday ? "Firmalukket" : "Helligdag";
}

function recurrenceText(cd: ClosedDayResponseDTO): string {
    if (!cd.isRecurring) return "Nej";
    return cd.recurringUntil ? `Hvert år til og med ${formatDate(cd.recurringUntil)}` : "Hvert år";
}

export function ClosedDaysPage() {
    const { user } = useAuth();
    const isAdmin = user?.role?.id === UserRole.Admin;

    const [closedDays, setClosedDays] = useState<ClosedDayResponseDTO[] | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [success, setSuccess] = useState<string | null>(null);
    const [showDeleted, setShowDeleted] = useState(false);

    // Create + edit state (admin only)
    const [editingId, setEditingId] = useState<string | null>(null);
    const [name, setName] = useState("");
    const [type, setType] = useState<ClosedDayType>(ClosedDayType.PublicHoliday);
    const [date, setDate] = useState("");
    const [isRecurring, setIsRecurring] = useState(false);
    const [recurringUntil, setRecurringUntil] = useState("");
    const [busy, setBusy] = useState(false);

    // Delete/restore state (admin only)
    const [confirmId, setConfirmId] = useState<string | null>(null);
    const [togglingId, setTogglingId] = useState<string | null>(null);

    const load = useCallback(async () => {
        try {
            const { data } = await api.closedDay.closedDayGetClosedDays();
            setClosedDays(data);
            setError(null);
        } catch (err) {
            setError(closedDayErrorMessage(err));
        }
    }, []);

    useEffect(() => {load();}, [load]);

    function resetForm() {
        setEditingId(null);
        setName("");
        setType(ClosedDayType.PublicHoliday);
        setDate("");
        setIsRecurring(false);
        setRecurringUntil("");
    }

    function startEdit(cd: ClosedDayResponseDTO) {
        setSuccess(null);
        setError(null);
        setEditingId(cd.id ?? null);
        setName(cd.name ?? "");
        setType(cd.type ?? ClosedDayType.PublicHoliday);
        setDate(cd.date ?? "");
        setIsRecurring(cd.isRecurring ?? false);
        setRecurringUntil(cd.recurringUntil ?? "");
        window.scrollTo({ top: 0, behavior: "smooth" });
    }

    async function onSubmit(e: FormEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);
        setSuccess(null);

        const body = {
            name: name.trim(),
            type,
            date,
            isRecurring,
            recurringUntil: isRecurring && recurringUntil ? recurringUntil : null,
        };

        setBusy(true);
        try {
            if (editingId) {
                await api.closedDay.closedDayUpdateClosedDay(body, { id: editingId });
                setSuccess(`Lukkedagen "${body.name}" er opdateret`);
            } else {
                await api.closedDay.closedDayCreateClosedDay(body);
                setSuccess(`Lukkedagen "${body.name}" er oprettet`);
            }
            resetForm();
            await load();
        } catch (err) {
            setError(closedDayErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    async function toggleDeleted(cd: ClosedDayResponseDTO) {
        if (!cd.id) return;
        setConfirmId(null);
        setTogglingId(cd.id);
        setError(null);
        setSuccess(null);
        try {
            await api.closedDay.closedDayToggleDelete({ id: cd.id });
            if (editingId === cd.id) resetForm();
            await load();
        } catch (err) {
            setError(closedDayErrorMessage(err));
        } finally {
            setTogglingId(null);
        }
    }

    // Everyone sees only active closed days. Admins can choose to also see deleted ones.
    const visible = (closedDays ?? []).filter(cd => (isAdmin && showDeleted) || !cd.isDeleted);

    return (
        <div className="w-full max-w-5xl space-y-6">
            <div>
                <h1 className="text-2xl font-semibold">Lukkedage</h1>
                <p className="text-muted-foreground">
                    Helligdage og firmalukkedage koster ikke ferie, hvis de ligger i en ferieanmodning. Ændringer gælder
                    kun nye anmodninger – allerede oprettede anmodninger bliver ikke genberegnet.
                </p>
            </div>

            {success && (
                <Alert>
                    <AlertDescription>{success}</AlertDescription>
                </Alert>
            )}

            {error && (
                <Alert variant="destructive">
                    <AlertDescription>{error}</AlertDescription>
                </Alert>
            )}

            {isAdmin && (
                <Card>
                    <CardHeader>
                        <CardTitle>{editingId ? "Rediger lukkedag" : "Opret lukkedag"}</CardTitle>
                        <CardDescription>
                            Hvis en helligdag og en firmalukkedag falder på samme dato, tælles dagen kun én gang.
                        </CardDescription>
                    </CardHeader>
                    <CardContent>
                        <form onSubmit={onSubmit} className="grid gap-4 sm:grid-cols-2">
                            <div className="grid gap-2">
                                <Label htmlFor="closed-name">Navn</Label>
                                <Input
                                    id="closed-name"
                                    value={name}
                                    maxLength={200}
                                    onChange={e => setName(e.target.value)}
                                    required
                                />
                            </div>

                            <div className="grid gap-2">
                                <Label htmlFor="closed-type">Type</Label>
                                <Select value={String(type)} onValueChange={v => setType(Number(v) as ClosedDayType)}>
                                    <SelectTrigger id="closed-type" className="w-full">
                                        <SelectValue />
                                    </SelectTrigger>
                                    <SelectContent>
                                        <SelectItem value={String(ClosedDayType.PublicHoliday)}>
                                            {typeLabel(ClosedDayType.PublicHoliday)}
                                        </SelectItem>
                                        <SelectItem value={String(ClosedDayType.CompanyHoliday)}>
                                            {typeLabel(ClosedDayType.CompanyHoliday)}
                                        </SelectItem>
                                    </SelectContent>
                                </Select>
                            </div>

                            <div className="grid gap-2">
                                <Label htmlFor="closed-date">Dato</Label>
                                <Input
                                    id="closed-date"
                                    type="date"
                                    value={date}
                                    onChange={e => setDate(e.target.value)}
                                    required
                                />
                            </div>

                            <div className="flex items-end gap-2 pb-2">
                                <input
                                    id="closed-recurring"
                                    type="checkbox"
                                    className="size-4"
                                    checked={isRecurring}
                                    onChange={e => setIsRecurring(e.target.checked)}
                                />
                                <Label htmlFor="closed-recurring">Gentages hvert år</Label>
                            </div>

                            {isRecurring && (
                                <div className="grid gap-2">
                                    <Label htmlFor="closed-until">Gentages til og med (valgfri)</Label>
                                    <Input
                                        id="closed-until"
                                        type="date"
                                        min={date || undefined}
                                        value={recurringUntil}
                                        onChange={e => setRecurringUntil(e.target.value)}
                                    />
                                </div>
                            )}

                            <div className="flex gap-2 sm:col-span-2">
                                <Button type="submit" disabled={busy}>
                                    {!editingId && <Plus />}
                                    {busy ? "Gemmer..." : editingId ? "Gem ændringer" : "Opret lukkedag"}
                                </Button>
                                {editingId && (
                                    <Button type="button" variant="outline" onClick={resetForm}>
                                        Annullér
                                    </Button>
                                )}
                            </div>
                        </form>
                    </CardContent>
                </Card>
            )}


            {isAdmin && (
                <div className="flex items-center gap-2">
                    <input
                        id="show-deleted"
                        type="checkbox"
                        className="size-4"
                        checked={showDeleted}
                        onChange={e => setShowDeleted(e.target.checked)}
                    />
                    <Label htmlFor="show-deleted">Vis slettede lukkedage</Label>
                </div>
            )}

            {!closedDays && !error && <p className="text-muted-foreground">Henter lukkedage…</p>}

            {closedDays && visible.length === 0 && (
                <Card>
                    <CardContent className="text-muted-foreground">Der er ingen lukkedage endnu.</CardContent>
                </Card>
            )}

            {closedDays && visible.length > 0 && (
                <Card>
                    <CardContent>
                        <Table>
                            <TableHeader>
                                <TableRow>
                                    <TableHead>Dato</TableHead>
                                    <TableHead>Navn</TableHead>
                                    <TableHead>Type</TableHead>
                                    <TableHead>Gentages</TableHead>
                                    {isAdmin && <TableHead className="text-right">Handlinger</TableHead>}
                                </TableRow>
                            </TableHeader>
                            <TableBody>
                                {visible.map(cd => {
                                    const id = cd.id ?? "";
                                    return (
                                        <TableRow key={id} className={cd.isDeleted ? "opacity-60" : undefined}>
                                            <TableCell className="font-medium">{formatDate(cd.date)}</TableCell>
                                            <TableCell>
                                                {cd.name}
                                                {cd.isDeleted && (
                                                    <Badge variant="outline" className="ml-2 border-dashed">
                                                        Slettet
                                                    </Badge>
                                                )}
                                            </TableCell>
                                            <TableCell>
                                                <Badge
                                                    variant={
                                                        cd.type === ClosedDayType.CompanyHoliday ? "secondary" : "default"
                                                    }
                                                >
                                                    {typeLabel(cd.type)}
                                                </Badge>
                                            </TableCell>
                                            <TableCell className="text-muted-foreground">{recurrenceText(cd)}</TableCell>
                                            {isAdmin && (
                                                <TableCell className="text-right">
                                                    {confirmId === id ? (
                                                        <div className="flex flex-col items-end gap-2">
                                                            <span className="max-w-56 text-xs text-muted-foreground">
                                                                Slette denne lukkedag? Dagen tæller så som en almindelig
                                                                arbejdsdag i nye ferieanmodninger.
                                                            </span>
                                                            <div className="flex gap-2">
                                                                <Button
                                                                    size="sm"
                                                                    variant="destructive"
                                                                    onClick={() => toggleDeleted(cd)}
                                                                >
                                                                    Ja, slet
                                                                </Button>
                                                                <Button
                                                                    size="sm"
                                                                    variant="outline"
                                                                    onClick={() => setConfirmId(null)}
                                                                >
                                                                    Annullér
                                                                </Button>
                                                            </div>
                                                        </div>
                                                    ) : (
                                                        <div className="flex justify-end gap-2">
                                                            {!cd.isDeleted && (
                                                                <Button size="sm" variant="outline" onClick={() => startEdit(cd)}>
                                                                    Rediger
                                                                </Button>
                                                            )}
                                                            <Button
                                                                size="sm"
                                                                variant="outline"
                                                                disabled={togglingId === id}
                                                                onClick={() => (cd.isDeleted ? toggleDeleted(cd) : setConfirmId(id))}
                                                            >
                                                                {cd.isDeleted ? "Gendan" : "Slet"}
                                                            </Button>
                                                        </div>
                                                    )}
                                                </TableCell>
                                            )}
                                        </TableRow>
                                    );
                                })}
                            </TableBody>
                        </Table>
                    </CardContent>
                </Card>
            )}
        </div>
    );
}