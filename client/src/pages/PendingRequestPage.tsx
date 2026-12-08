import type { PendingHolidayRequestDTO } from "@/api/Api";
import { api } from "@/api/client";
import { errorMessage } from "@/api/errors";
import { formatDate, formatHours, typeLabel } from "@/holiday/balance";
import { warningsOf } from "@/holiday/warnings";
import { useRequestList } from "@/hooks/useRequestList";  
import { DecisionActions } from "@/components/DecisionAction";  
import { PageAlerts } from "@/components/PageAlerts";  
import { InlineRuleWarnings } from "@/components/RuleWarnings";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

export function PendingRequestsPage() {
    const { items: requests, error, message, busyId, runAction, clearAlerts } = useRequestList(
        () => api.holiday.holidayGetPendingRequests(),
        errorMessage,  
    );

    function approve(r: PendingHolidayRequestDTO) {
       
        runAction(r.id!, async () => {
            await api.holiday.holidayApproveRequest(r.id!);
            return `Ferien for ${r.username} er godkendt.`;
        });
    }
    
    function deny(r: PendingHolidayRequestDTO, reason: string) {
        
        runAction(r.id!, async () => {
            await api.holiday.holidayDenyRequest(r.id!, { reason });
            return `Ferien for ${r.username} er afvist.`;
        });
    }

    return (
        <Card className="w-full max-w-5xl">
            <CardHeader>
                <CardTitle>Ferieanmodninger</CardTitle>
                <CardDescription>
                    Ældste først. Saldoen er medarbejderens saldo ved feriens start, hvis du godkender. Røde fejl
                    forhindrer godkendelse, advarsler er op til dig.
                </CardDescription>
            </CardHeader>
            <CardContent className="grid gap-4">
                <PageAlerts error={error} message={message} />

                {requests === null && !error && <p className="text-sm text-muted-foreground">Henter anmodninger...</p>}
                {requests?.length === 0 && <p className="text-sm text-muted-foreground">Der er ingen anmodninger, der venter.</p>}

                {requests && requests.length > 0 && (
                    <Table>
                        <TableHeader>
                            <TableRow>
                                <TableHead>Medarbejder</TableHead>
                                <TableHead>Periode</TableHead>
                                <TableHead>Type</TableHead>
                                <TableHead className="text-right">Timer</TableHead>
                                <TableHead className="text-right">Saldo bagefter</TableHead>
                                <TableHead>Sendt</TableHead>
                                <TableHead />
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {requests.map(r => {
                                const after = r.balanceAfter ?? 0;
                                return (
                                    <TableRow key={r.id}>
                                        <TableCell className="font-medium">{r.username}</TableCell>
                                        <TableCell>
                                            {formatDate(r.startDate)} - {formatDate(r.endDate)}
                                            {r.problem && <p className="text-sm text-destructive">{r.problem}</p>}
                                            <InlineRuleWarnings warnings={warningsOf(r.warnings)} />
                                        </TableCell>
                                        <TableCell>{typeLabel(r.holidayType ?? "")}</TableCell>
                                        <TableCell className="text-right">{formatHours(r.hours ?? 0)}</TableCell>
                                        <TableCell className={after < 0 ? "text-right text-destructive" : "text-right"}>
                                            {formatHours(after)}
                                        </TableCell>
                                        <TableCell>{formatDate(r.createdAt?.slice(0, 10))}</TableCell>
                                        <TableCell className="text-right">
                                            {/* CHANGED: was ~30 copied lines of Godkend/Afvis buttons + reason input */}
                                            <DecisionActions
                                                busy={busyId === r.id}
                                                canApprove={!r.problem}
                                                onApprove={() => approve(r)}
                                                onDeny={reason => deny(r, reason)}
                                                onStartDeny={clearAlerts}
                                            />
                                        </TableCell>
                                    </TableRow>
                                );
                            })}
                        </TableBody>
                    </Table>
                )}
            </CardContent>
        </Card>
    );
}