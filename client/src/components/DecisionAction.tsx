/*
 handles approving, denying with a reason, and cancelling a denial
*/
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";

type Props = {
    busy: boolean;
    canApprove?: boolean;
    onApprove: () => void;
    onDeny: (reason: string) => void;
    onStartDeny?: () => void;
};

// "Godkend" / "Afvis" buttons
export function DecisionActions({ busy, canApprove = true, onApprove, onDeny, onStartDeny }: Props) {
    const [denying, setDenying] = useState(false);
    const [reason, setReason] = useState("");

    function startDeny() {
        setReason("");
        setDenying(true);
        onStartDeny?.();
    }

    if (denying) {
        return (
            <div className="flex items-center justify-end gap-2">
                <Input
                    className="w-56"
                    placeholder="Begrundelse"
                    value={reason}
                    maxLength={500}
                    onChange={e => setReason(e.target.value)}
                    autoFocus
                />
                <Button size="sm" variant="destructive" disabled={busy || !reason.trim()} onClick={() => onDeny(reason.trim())}>
                    Afvis
                </Button>
                <Button size="sm" variant="outline" disabled={busy} onClick={() => setDenying(false)}>
                    Fortryd
                </Button>
            </div>
        );
    }

    return (
        <div className="flex justify-end gap-2">
            <Button size="sm" disabled={busy || !canApprove} onClick={onApprove}>
                Godkend
            </Button>
            <Button size="sm" variant="outline" disabled={busy} onClick={startDeny}>
                Afvis
            </Button>
        </div>
    );
}