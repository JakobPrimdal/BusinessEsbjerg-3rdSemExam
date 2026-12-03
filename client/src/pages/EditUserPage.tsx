import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Link, useLocation, useParams } from "react-router";
import { ArrowLeft } from "lucide-react";
import type { AdminUserDTO, AdminUserDetailDTO, SalaryDTO, WorkHourDTO } from "@/api/Api";
import { api } from "@/api/client";
import { useAuth } from "@/auth/AuthContext";
import { formatDate, todayIso } from "@/holiday/balance";
import {
    ROLE_OPTIONS,
    WEEKDAYS,
    adminErrorMessage,
    currentOf,
    formatDayHours,
    formatSalary,
    formatWeeklyHours,
    isEmployee,
    roleLabel,
    validateHours,
    validateSalary,
    type WeekHours,
} from "@/admin/users";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

export function EditUserPage() {
    const { userId = "" } = useParams();
    const location = useLocation();
    const { user: me } = useAuth();
    const justCreated = (location.state as { created?: boolean } | null)?.created === true;

    const [detail, setDetail] = useState<AdminUserDetailDTO | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [message, setMessage] = useState<string | null>(
        justCreated ? "Brugeren er oprettet. Registrér arbejdstid og løn, hvis det er en medarbejder." : null,
    );

    const load = useCallback(async () => {
        try {
            const { data } = await api.userAdmin.userAdminGetUser(userId);
            setDetail(data);
            setError(null);
        } catch (err) {
            setError(adminErrorMessage(err));
        }
    }, [userId]);

    useEffect(() => {
        load();
    }, [load]);

    // Every section reports back here: show the message and fetch the user again
    async function saved(text: string) {
        setMessage(text);
        await load();
    }

    const user = detail?.user;
    const isMe = user?.userId === me?.userId;

    return (
        <div className="w-full max-w-3xl space-y-6">
            <Button asChild variant="ghost" size="sm">
                <Link to="/admin/brugere">
                    <ArrowLeft />
                    Alle brugere
                </Link>
            </Button>

            {error && (
                <Alert variant="destructive">
                    <AlertDescription>{error}</AlertDescription>
                </Alert>
            )}

            {!detail && !error && <p className="text-muted-foreground">Henter bruger...</p>}

            {detail && user && (
                <>
                    <div className="flex items-center gap-3">
                        <h1 className="text-2xl font-semibold">{user.username}</h1>
                        {user.isActive ? <Badge>Aktiv</Badge> : <Badge variant="outline">Deaktiveret</Badge>}
                    </div>

                    {message && (
                        <Alert>
                            <AlertDescription>{message}</AlertDescription>
                        </Alert>
                    )}

                    <RoleSection user={user} isMe={isMe} onSaved={saved} />

                    {isEmployee(user.role) ? (
                        <>
                            <HoursSection userId={userId} rows={detail.workHours ?? []} onSaved={saved} />
                            <SalarySection userId={userId} rows={detail.salaries ?? []} onSaved={saved} />
                        </>
                    ) : (
                        <p className="text-sm text-muted-foreground">
                            Arbejdstid og løn registreres kun for medarbejdere.
                        </p>
                    )}

                    <StatusSection user={user} isMe={isMe} onSaved={saved} />
                </>
            )}
        </div>
    );
}

type SectionProps = { onSaved: (message: string) => Promise<void> };

function RoleSection({ user, isMe, onSaved }: SectionProps & { user: AdminUserDTO; isMe: boolean }) {
    const [role, setRole] = useState(user.role?.name ?? "User");
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);

    async function onSubmit(e: FormEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);
        setBusy(true);
        try {
            const { data } = await api.userAdmin.userAdminChangeRole(user.userId!, { role });
            await onSaved(`Rollen er ændret til ${roleLabel(data.role)}. Brugeren skal logge ind igen.`);
        } catch (err) {
            setError(adminErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <Card>
            <CardHeader>
                <CardTitle>Rolle</CardTitle>
                <CardDescription>Der kan kun være én aktiv ferieansvarlig og én aktiv administrator.</CardDescription>
            </CardHeader>
            <CardContent>
                {isMe ? (
                    <p className="text-sm text-muted-foreground">Du kan ikke ændre rolle på din egen konto.</p>
                ) : (
                    <form onSubmit={onSubmit} className="flex flex-wrap items-end gap-3">
                        <div className="grid gap-2">
                            <Label htmlFor="role">Rolle</Label>
                            <Select value={role} onValueChange={setRole}>
                                <SelectTrigger id="role" className="w-48">
                                    <SelectValue />
                                </SelectTrigger>
                                <SelectContent>
                                    {ROLE_OPTIONS.map(r => (
                                        <SelectItem key={r.value} value={r.value}>
                                            {r.label}
                                        </SelectItem>
                                    ))}
                                </SelectContent>
                            </Select>
                        </div>
                        <Button type="submit" disabled={busy || role === user.role?.name}>
                            {busy ? "Gemmer..." : "Gem rolle"}
                        </Button>
                    </form>
                )}
                {error && (
                    <Alert variant="destructive" className="mt-4">
                        <AlertDescription>{error}</AlertDescription>
                    </Alert>
                )}
            </CardContent>
        </Card>
    );
}

function HoursSection({ userId, rows, onSaved }: SectionProps & { userId: string; rows: WorkHourDTO[] }) {
    const today = todayIso();
    const current = currentOf(rows, today);
    const [validFrom, setValidFrom] = useState(today);
    const [hours, setHours] = useState<WeekHours>({
        monHours: String(current?.monHours ?? 7.5),
        tueHours: String(current?.tueHours ?? 7.5),
        wedHours: String(current?.wedHours ?? 7.5),
        thuHours: String(current?.thuHours ?? 7.5),
        friHours: String(current?.friHours ?? 7),
    });
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);

    async function onSubmit(e: FormEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);
        const invalid = validateHours(hours);
        if (invalid) {
            setError(invalid);
            return;
        }

        setBusy(true);
        try {
            await api.holiday.holidayAddWorkHours({
                userId,
                validFrom,
                monHours: Number(hours.monHours),
                tueHours: Number(hours.tueHours),
                wedHours: Number(hours.wedHours),
                thuHours: Number(hours.thuHours),
                friHours: Number(hours.friHours),
                satHours: 0,
                sunHours: 0,
            });
            await onSaved(`Arbejdstiden er gemt og gælder fra ${formatDate(validFrom)}.`);
        } catch (err) {
            setError(adminErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <Card>
            <CardHeader>
                <CardTitle>Arbejdstid</CardTitle>
                <CardDescription>
                    Nu: {formatWeeklyHours(current?.weeklyHours)}. En ændring gælder fra den valgte dato, så
                    tidligere optjent ferie ikke ændres.
                </CardDescription>
            </CardHeader>
            <CardContent className="space-y-4">
                <form onSubmit={onSubmit} className="grid gap-4">
                    <div className="grid grid-cols-5 gap-2">
                        {WEEKDAYS.map(day => (
                            <div key={day.key} className="grid gap-1">
                                <Label htmlFor={day.key}>{day.label}</Label>
                                <Input
                                    id={day.key}
                                    type="number"
                                    min={0}
                                    max={24}
                                    step={0.25}
                                    value={hours[day.key]}
                                    onChange={e => setHours(h => ({ ...h, [day.key]: e.target.value }))}
                                />
                            </div>
                        ))}
                    </div>
                    <div className="flex flex-wrap items-end gap-3">
                        <div className="grid gap-2">
                            <Label htmlFor="hours-from">Gælder fra</Label>
                            <Input
                                id="hours-from"
                                type="date"
                                value={validFrom}
                                onChange={e => setValidFrom(e.target.value)}
                                required
                            />
                        </div>
                        <Button type="submit" disabled={busy || !validFrom}>
                            {busy ? "Gemmer..." : "Gem arbejdstid"}
                        </Button>
                    </div>
                </form>
                {error && (
                    <Alert variant="destructive">
                        <AlertDescription>{error}</AlertDescription>
                    </Alert>
                )}
                {rows.length > 0 && (
                    <Table>
                        <TableHeader>
                            <TableRow>
                                <TableHead>Gælder fra</TableHead>
                                {WEEKDAYS.map(day => (
                                    <TableHead key={day.key} className="text-right">
                                        {day.label}
                                    </TableHead>
                                ))}
                                <TableHead className="text-right">I alt</TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {rows.map(r => (
                                <TableRow key={r.id}>
                                    <TableCell>{formatDate(r.validFrom)}</TableCell>
                                    {WEEKDAYS.map(day => (
                                        <TableCell key={day.key} className="text-right">
                                            {formatDayHours(r[day.key])}
                                        </TableCell>
                                    ))}
                                    <TableCell className="text-right">{formatWeeklyHours(r.weeklyHours)}</TableCell>
                                </TableRow>
                            ))}
                        </TableBody>
                    </Table>
                )}
            </CardContent>
        </Card>
    );
}

function SalarySection({ userId, rows, onSaved }: SectionProps & { userId: string; rows: SalaryDTO[] }) {
    const today = todayIso();
    const current = currentOf(rows, today);
    const [validFrom, setValidFrom] = useState(today);
    const [amount, setAmount] = useState(current ? String(current.monthlySalary) : "");
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);

    async function onSubmit(e: FormEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);
        const invalid = validateSalary(amount);
        if (invalid) {
            setError(invalid);
            return;
        }

        setBusy(true);
        try {
            const { data } = await api.userAdmin.userAdminSetSalary(userId, {
                validFrom,
                monthlySalary: Number(amount),
            });
            await onSaved(`Lønnen er gemt: ${formatSalary(data.monthlySalary)} fra ${formatDate(data.validFrom)}.`);
        } catch (err) {
            setError(adminErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <Card>
            <CardHeader>
                <CardTitle>Løn</CardTitle>
                <CardDescription>
                    Nu: {formatSalary(current?.monthlySalary)} pr. måned. En ændring gælder fra den valgte dato.
                </CardDescription>
            </CardHeader>
            <CardContent className="space-y-4">
                <form onSubmit={onSubmit} className="flex flex-wrap items-end gap-3">
                    <div className="grid gap-2">
                        <Label htmlFor="salary">Månedsløn (kr.)</Label>
                        <Input
                            id="salary"
                            type="number"
                            min={1}
                            step={0.01}
                            className="w-40"
                            value={amount}
                            onChange={e => setAmount(e.target.value)}
                        />
                    </div>
                    <div className="grid gap-2">
                        <Label htmlFor="salary-from">Gælder fra</Label>
                        <Input
                            id="salary-from"
                            type="date"
                            value={validFrom}
                            onChange={e => setValidFrom(e.target.value)}
                            required
                        />
                    </div>
                    <Button type="submit" disabled={busy || !validFrom}>
                        {busy ? "Gemmer..." : "Gem løn"}
                    </Button>
                </form>
                {error && (
                    <Alert variant="destructive">
                        <AlertDescription>{error}</AlertDescription>
                    </Alert>
                )}
                {rows.length > 0 && (
                    <Table>
                        <TableHeader>
                            <TableRow>
                                <TableHead>Gælder fra</TableHead>
                                <TableHead className="text-right">Månedsløn</TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {rows.map(r => (
                                <TableRow key={r.id}>
                                    <TableCell>{formatDate(r.validFrom)}</TableCell>
                                    <TableCell className="text-right">{formatSalary(r.monthlySalary)}</TableCell>
                                </TableRow>
                            ))}
                        </TableBody>
                    </Table>
                )}
            </CardContent>
        </Card>
    );
}

function StatusSection({ user, isMe, onSaved }: SectionProps & { user: AdminUserDTO; isMe: boolean }) {
    const [confirming, setConfirming] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);

    async function run(action: "deactivate" | "activate") {
        setError(null);
        setBusy(true);
        try {
            if (action === "deactivate") {
                await api.userAdmin.userAdminDeactivate(user.userId!);
                await onSaved("Brugeren er deaktiveret og logget ud. Historik og log er bevaret.");
            } else {
                await api.userAdmin.userAdminActivate(user.userId!);
                await onSaved("Brugeren er aktiv igen. Husk at registrere arbejdstid, hvis det er en medarbejder.");
            }
            setConfirming(false);
        } catch (err) {
            setError(adminErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <Card>
            <CardHeader>
                <CardTitle>Status</CardTitle>
                <CardDescription>
                    En deaktiveret bruger kan ikke logge ind og optjener ikke ferie. Intet slettes.
                </CardDescription>
            </CardHeader>
            <CardContent className="space-y-4">
                {isMe ? (
                    <p className="text-sm text-muted-foreground">Du kan ikke deaktivere din egen konto.</p>
                ) : user.isActive ? (
                    confirming ? (
                        <div className="flex flex-wrap items-center gap-2">
                            <span className="text-sm">Deaktivér {user.username}?</span>
                            <Button variant="destructive" disabled={busy} onClick={() => run("deactivate")}>
                                {busy ? "Deaktiverer..." : "Ja, deaktivér"}
                            </Button>
                            <Button variant="outline" disabled={busy} onClick={() => setConfirming(false)}>
                                Fortryd
                            </Button>
                        </div>
                    ) : (
                        <Button variant="outline" onClick={() => setConfirming(true)}>
                            Deaktivér bruger
                        </Button>
                    )
                ) : (
                    <Button disabled={busy} onClick={() => run("activate")}>
                        {busy ? "Aktiverer..." : "Genaktivér bruger"}
                    </Button>
                )}
                {error && (
                    <Alert variant="destructive">
                        <AlertDescription>{error}</AlertDescription>
                    </Alert>
                )}
            </CardContent>
        </Card>
    );
}