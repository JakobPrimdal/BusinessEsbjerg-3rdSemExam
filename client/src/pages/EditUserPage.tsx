import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Link, useLocation, useParams } from "react-router";
import { ArrowLeft } from "lucide-react";
import type { AdminUserDTO, AdminUserDetailDTO, WorkHourDTO } from "@/api/Api";
import { UserRole } from "@/api/Api";
import { api } from "@/api/client";
import { useAuth } from "@/auth/AuthContext";
import { formatDate, todayIso } from "@/holiday/balance";
import {
    ROLE_OPTIONS,
    WEEKDAYS,
    adminErrorMessage,
    currentOf,
    formatDayTimes,
    formatWeeklyHours,
    isEmployee,
    roleLabel,
    timesOf,
    validateTimes,
    weeklyHoursOf,
} from "@/admin/users";
import { DatePicker } from "@/components/DatePicker";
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
        justCreated ? "Brugeren er oprettet. Registrér arbejdstid, hvis det er en medarbejder." : null,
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
    const isAdmin = me?.role?.id === UserRole.Admin;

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

                    {isAdmin && <RoleSection user={user} isMe={isMe} onSaved={saved} />}

                    {isEmployee(user.role) ? (
                        <HoursSection userId={userId} rows={detail.workHours ?? []} onSaved={saved} />
                    ) : (
                        <p className="text-sm text-muted-foreground">
                            Arbejdstid registreres kun for medarbejdere.
                        </p>
                    )}

                    {isAdmin && <StatusSection user={user} isMe={isMe} onSaved={saved} />}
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
    const [times, setTimes] = useState(timesOf(current));
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);
    const [togglingId, setTogglingId] = useState<string | null>(null);

    async function onSubmit(e: FormEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);
        const invalid = validateTimes(times);
        if (invalid) {
            setError(invalid);
            return;
        }

        if (rows.length > 0 && new Date(`${validFrom}T00:00:00`).getDay() !== 1) {
            setError("En ændring af arbejdstid skal starte på en mandag");
            return;
        }

        // Empty fields are sent as null = day off
        const day = (d: { start: string; end: string }) => ({ start: d.start || null, end: d.end || null });

        setBusy(true);
        try {
            await api.workSchedule.workScheduleChangeWorkHours({
                userId,
                validFrom,
                mon: day(times.mon),
                tue: day(times.tue),
                wed: day(times.wed),
                thu: day(times.thu),
                fri: day(times.fri),
            });
            await onSaved(`Arbejdstiden er gemt og gælder fra ${formatDate(validFrom)}.`);
        } catch (err) {
            setError(adminErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    async function toggleSchedule(id: string, isActive: boolean) {
        setError(null);
        setTogglingId(id);

        try {
            await api.workSchedule.workScheduleToggleWorkSchedule({ id });

            await onSaved(
                isActive ? "Arbejdstidsplanen er deaktiveret." : "Arbejdstidsplanen er genaktiveret."
            );
        } catch (err) {
            setError(adminErrorMessage(err));
        } finally {
            setTogglingId(null);
        }
    }

    return (
        <Card>
            <CardHeader>
                <CardTitle>Arbejdstid</CardTitle>
                <CardDescription>
                    Nu: {formatWeeklyHours(current?.weeklyHours)}. Ved en ændring bevares antallet af resterende
                    feriedage, og timerne omregnes til de nye daglige arbejdstimer.
                </CardDescription>
            </CardHeader>
            <CardContent className="space-y-4">
                <form onSubmit={onSubmit} className="grid gap-4">
                    <div className="grid gap-2">
                        {WEEKDAYS.map(day => (
                            <div key={day.key} className="grid grid-cols-[3rem_1fr_1fr] items-center gap-2">
                                <Label htmlFor={`${day.key}-start`}>{day.label}</Label>
                                <Input
                                    id={`${day.key}-start`}
                                    type="time"
                                    value={times[day.key].start}
                                    onChange={e =>
                                        setTimes(t => ({ ...t, [day.key]: { ...t[day.key], start: e.target.value } }))
                                    }
                                />
                                <Input
                                    id={`${day.key}-end`}
                                    type="time"
                                    value={times[day.key].end}
                                    onChange={e =>
                                        setTimes(t => ({ ...t, [day.key]: { ...t[day.key], end: e.target.value } }))
                                    }
                                />
                            </div>
                        ))}
                        <p className="text-sm text-muted-foreground">
                            I alt: {formatWeeklyHours(weeklyHoursOf(times))}. Tomme felter = fridag.
                        </p>
                    </div>
                    <div className="flex flex-wrap items-end gap-3">
                        <div className="grid gap-2">
                            <Label htmlFor="hours-from">Gælder fra{rows.length > 0 ? " (en mandag)" : ""}</Label>
                            <DatePicker
                                id="hours-from"
                                className="w-56"
                                value={validFrom}
                                onChange={setValidFrom}
                                min={rows.length > 0 ? today : undefined}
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
                                <TableHead>Status</TableHead>
                                <TableHead>Handling</TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {rows.map(r => (
                                <TableRow key={r.id}>
                                    <TableCell>{formatDate(r.validFrom)}</TableCell>
                                    {WEEKDAYS.map(day => (
                                        <TableCell key={day.key} className="text-right whitespace-nowrap">
                                            {formatDayTimes(r[day.key])}
                                        </TableCell>
                                    ))}
                                    <TableCell className="text-right">
                                        {formatWeeklyHours(r.weeklyHours)}
                                    </TableCell>

                                    <TableCell>
                                        {r.isActive
                                            ? <Badge>Aktiv</Badge>
                                            : <Badge variant="outline">Inaktiv</Badge>}
                                    </TableCell>

                                    <TableCell>
                                        <Button size="sm" variant={r.isActive ? "destructive" : "outline"} disabled={togglingId === r.id || r.weeklyHours === 0} onClick={() => toggleSchedule(r.id!, r.isActive ?? false)}>
                                            {togglingId === r.id ? "Gemmer..." : r.isActive ? "Deaktivér" : "Genaktivér"}
                                        </Button>
                                    </TableCell>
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