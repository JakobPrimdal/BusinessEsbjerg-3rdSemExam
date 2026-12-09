import type { PendingHolidayRequestDTO } from "@/api/Api";
import { formatDate, formatHours, typeLabel } from "@/holiday/balance";
import { formatSentDate, waitingDays, waitingLabel } from "@/holiday/pending";
import { warningsOf } from "@/holiday/warnings";
import { InlineRuleWarnings } from "@/components/RuleWarnings";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";

type Props = {
    requests: PendingHolidayRequestDTO[];
    busyId: string | null;
    denyId: string | null;
    reason: string;
    onReasonChange: (reason: string) => void;
    onApprove: (r: PendingHolidayRequestDTO) => void;
    onStartDeny: (id: string) => void;
    onCancelDeny: () => void;
    onDeny: (r: PendingHolidayRequestDTO) => void;
};

// The list view: one card per request, oldest first, with the decision buttons on the card.
// Uses the same approve/deny handlers as the table, so both views behave the same.
export function PendingRequestCards({
    requests,
    busyId,
    denyId,
    reason,
    onReasonChange,
    onApprove,
    onStartDeny,
    onCancelDeny,
    onDeny,
}: Props) {
    return (
        <div className="grid gap-3">
            {requests.map(r => {
                const after = r.balanceAfter ?? 0;
                const busy = busyId === r.id;
                return (
                    <Card key={r.id} className="gap-3 py-4">
                        <CardContent className="grid gap-3">
                            <div className="flex flex-wrap items-center justify-between gap-2">
                                <div className="flex flex-wrap items-center gap-2">
                                    <span className="text-lg font-semibold">{r.username}</span>
                                    <Badge variant="outline">{typeLabel(r.holidayType ?? "")}</Badge>
                                </div>
                                <span className="text-sm text-muted-foreground">
                                    {waitingLabel(waitingDays(r.createdAt ?? ""))} (sendt {formatSentDate(r.createdAt)})
                                </span>
                            </div>

                            <div className="grid gap-1 text-sm sm:grid-cols-3">
                                <div>
                                    <p className="text-muted-foreground">Periode</p>
                                    <p className="font-medium">
                                        {formatDate(r.startDate)} - {formatDate(r.endDate)}
                                    </p>
                                </div>
                                <div>
                                    <p className="text-muted-foreground">Timer</p>
                                    <p className="font-medium">{formatHours(r.hours ?? 0)}</p>
                                </div>
                                <div>
                                    <p className="text-muted-foreground">Saldo efter godkendelse</p>
                                    <p className={after < 0 ? "font-medium text-destructive" : "font-medium"}>
                                        {formatHours(after)}
                                    </p>
                                </div>
                            </div>

                            {r.problem && <p className="text-sm text-destructive">{r.problem}</p>}
                            <InlineRuleWarnings warnings={warningsOf(r.warnings)} />

                            {denyId === r.id ? (
                                <div className="flex flex-wrap items-center justify-end gap-2">
                                    <Input
                                        className="w-full sm:w-72"
                                        placeholder="Begrundelse"
                                        value={reason}
                                        maxLength={500}
                                        onChange={e => onReasonChange(e.target.value)}
                                        autoFocus
                                    />
                                    <Button
                                        size="sm"
                                        variant="destructive"
                                        disabled={busy || !reason.trim()}
                                        onClick={() => onDeny(r)}
                                    >
                                        Afvis
                                    </Button>
                                    <Button size="sm" variant="outline" disabled={busy} onClick={onCancelDeny}>
                                        Fortryd
                                    </Button>
                                </div>
                            ) : (
                                <div className="flex justify-end gap-2">
                                    <Button size="sm" disabled={busy || !!r.problem} onClick={() => onApprove(r)}>
                                        Godkend
                                    </Button>
                                    <Button size="sm" variant="outline" disabled={busy} onClick={() => onStartDeny(r.id!)}>
                                        Afvis
                                    </Button>
                                </div>
                            )}
                        </CardContent>
                    </Card>
                );
            })}
        </div>
    );
}