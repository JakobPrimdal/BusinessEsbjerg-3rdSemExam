import { useEffect, useState } from "react";
import type { AdminUserDTO, EmployeeLeaveDTO } from "@/api/Api";
import { UserRole } from "@/api/Api";
import { api } from "@/api/client";
import { adminErrorMessage } from "@/admin/users";
import { formatDate, formatHours } from "@/holiday/balance";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";

export function EmployeeLeavePage() {
    const today = new Date().toISOString().slice(0, 10);

    const [employees, setEmployees] = useState<AdminUserDTO[] | null>(null);
    const [userId, setUserId] = useState("");
    const [lastWorkingDay, setLastWorkingDay] = useState(today);
    const [confirming, setConfirming] = useState(false);
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [result, setResult] = useState<EmployeeLeaveDTO | null>(null);
    
    useEffect(() => {
        api.userAdmin
            .userAdminGetUsers()
            .then(res => setEmployees(res.data.filter(u => u.isActive && u.role?.id === UserRole.User)))
            .catch(err => setError(adminErrorMessage(err)));
    }, []);

    async function registerLeave() {
        setBusy(true);
        setError(null);
        try {
            const { data } = await api.employeeLeave.employeeLeaveRegisterLeave(userId, { lastWorkingDay });
            setResult(data);
            setEmployees(list => list?.filter(u => u.userId !== userId) ?? null);
            setUserId("");
            setConfirming(false);
        } catch (err) {
            setError(adminErrorMessage(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <div className="w-full max-w-3xl space-y-6">
            <div>
                <h1 className="text-2xl font-semibold">Fratræden</h1>
                <p className="text-muted-foreground">
                    Registrer at en medarbejder fratræder. Ventende ferie og ferie efter sidste arbejdsdag annulleres, kontoen
                    deaktiveres, og den ubrugte ferie vises til lønsystemet.
                </p>
            </div>

            {error && (
                <Alert variant="destructive">
                    <AlertDescription>{error}</AlertDescription>
                </Alert>
            )}

            {result && (
                <Card>
                    <CardHeader>
                        <CardTitle>{result.username} er registreret som fratrådt</CardTitle>
                        <CardDescription>Sidste arbejdsdag: {formatDate(result.lastWorkingDay)}</CardDescription>
                    </CardHeader>
                    <CardContent className="grid gap-1">
                        <p>Ubrugt ferie: <strong>{formatHours(result.weeks1To5Hours ?? 0)}</strong></p>
                        <p>Ubrugt 6. ferieuge: <strong>{formatHours(result.week6Hours ?? 0)}</strong></p>
                        <p className="text-sm text-muted-foreground">
                            {result.cancelledRequests} ferieanmodning(er) annulleret. Lønsystemet står for udbetalingen.
                        </p>
                    </CardContent>
                </Card>
            )}

            <Card>
                <CardContent className="grid gap-4">
                    <div className="grid gap-2">
                        <Label htmlFor="employee">Medarbejder</Label>
                        <Select value={userId} onValueChange={v => { setUserId(v); setConfirming(false); }}>
                            <SelectTrigger id="employee" className="w-full">
                                <SelectValue placeholder={employees ? "Vælg medarbejder" : "Henter medarbejdere…"} />
                            </SelectTrigger>
                            <SelectContent>
                                {employees?.map(u => (
                                    <SelectItem key={u.userId} value={u.userId ?? ""}>
                                        {u.username}
                                    </SelectItem>
                                ))}
                            </SelectContent>
                        </Select>
                    </div>

                    <div className="grid gap-2">
                        <Label htmlFor="last-working-day">Sidste arbejdsdag</Label>
                        <Input
                            id="last-working-day"
                            type="date"
                            min={today}
                            value={lastWorkingDay}
                            onChange={e => { setLastWorkingDay(e.target.value); setConfirming(false); }}
                        />
                    </div>
                    
                    {confirming ? (
                        <div className="grid gap-3">
                            <Alert variant="destructive">
                                <AlertDescription>
                                    Er du sikker? Kontoen deaktiveres, og ferie efter {formatDate(lastWorkingDay)} annulleres.
                                </AlertDescription>
                            </Alert>
                            <div className="flex gap-2">
                                <Button variant="destructive" disabled={busy} onClick={registerLeave}>
                                    {busy ? "Registrerer..." : "Bekræft fratræden"}
                                </Button>
                                <Button variant="outline" disabled={busy} onClick={() => setConfirming(false)}>
                                    Fortryd
                                </Button>
                            </div>
                        </div>
                    ) : (
                        <Button disabled={!userId || !lastWorkingDay} onClick={() => setConfirming(true)}>
                            Registrer fratræden
                        </Button>
                    )}
                </CardContent>
            </Card>
        </div>
    );
}