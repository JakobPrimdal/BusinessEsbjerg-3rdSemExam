import type { CancellationRequestDTO } from "@/api/Api";
import { api } from "@/api/client";
import { holidayErrorMessage } from "@/api/errors";
import { formatDate, formatHours, typeLabel } from "@/holiday/balance";
import { useRequestList } from "@/hooks/useRequestList";  
import { DecisionActions } from "@/components/DecisionAction";  
import { PageAlerts } from "@/components/PageAlerts";  
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

export function CancellationRequestsPage() {
    
    const { items: requests, error, message, busyId, runAction, clearAlerts } = useRequestList(
        () => api.holiday.holidayGetCancellationRequests(),
        holidayErrorMessage,  
    );

    function approve(r: CancellationRequestDTO) {
        
        runAction(r.id!, async () => {
            const { data } = await api.holiday.holidayApproveCancellation(r.id!);
            return `Annulleringen for ${r.username} er godkendt. ${formatHours(data.hoursReturned ?? 0)} er givet tilbage.`;
        });
    }
    function deny(r: CancellationRequestDTO, reason: string) {
       
        runAction(r.id!, async () => {
            await api.holiday.holidayDenyCancellation(r.id!, { reason });
            return `Annulleringen for ${r.username} er afvist. Ferien er stadig godkendt.`;
        });
    }

    return (
        <Card className="w-full max-w-5xl">
            <CardHeader>
                <CardTitle>Annulleringer</CardTitle>
                <CardDescription>
                    Medarbejdere, der vil annullere godkendt ferie. Ældste først. Ferien gælder, indtil du godkender annulleringen.
                </CardDescription>
            </CardHeader>
            <CardContent className="grid gap-4">
                <PageAlerts error={error} message={message} />

                {requests === null && !error && <p className="text-sm text-muted-foreground">Henter annulleringer...</p>}
                {requests?.length === 0 && <p className="text-sm text-muted-foreground">Der er ingen annulleringer, der venter.</p>}

                {requests && requests.length > 0 && (
                    <Table>
                        <TableHeader>
                            <TableRow>
                                <TableHead>Medarbejder</TableHead>
                                <TableHead>Periode</TableHead>
                                <TableHead>Type</TableHead>
                                <TableHead className="text-right">Timer tilbage</TableHead>
                                <TableHead>Anmodet</TableHead>
                                <TableHead />
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {requests.map(r => (
                                <TableRow key={r.id}>
                                    <TableCell className="font-medium">{r.username}</TableCell>
                                    <TableCell>
                                        {formatDate(r.startDate)} - {formatDate(r.endDate)}
                                    </TableCell>
                                    <TableCell>{typeLabel(r.holidayType ?? "")}</TableCell>
                                    <TableCell className="text-right">{formatHours(r.hours ?? 0)}</TableCell>
                                    <TableCell>{formatDate(r.cancellationRequestedAt?.slice(0, 10))}</TableCell>
                                    <TableCell className="text-right">
                                        <DecisionActions
                                            busy={busyId === r.id}
                                            onApprove={() => approve(r)}
                                            onDeny={reason => deny(r, reason)}
                                            onStartDeny={clearAlerts}
                                        />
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