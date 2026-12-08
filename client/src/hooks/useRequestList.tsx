/* 
 To  store the same code for loading data,
 handling errors, showing success messages, 
 and tracking which button is busy in one place.
**/
import { useCallback, useEffect, useRef, useState } from "react";
import { errorMessage } from "@/api/errors";

type HasId = { id?: string | null };

// shared logic for pages (approve, deny, cancel)
export function useRequestList<T extends HasId>(
    fetchList: () => Promise<{ data: T[] }>,
    toMessage: (e: unknown) => string = errorMessage,
) {
    const [items, setItems] = useState<T[] | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [message, setMessage] = useState<string | null>(null);
    const [busyId, setBusyId] = useState<string | null>(null);
    
    const fetchRef = useRef(fetchList);
    const toMessageRef = useRef(toMessage);
    useEffect(() => {
        fetchRef.current = fetchList;
        toMessageRef.current = toMessage;
    });

    const reload = useCallback(async () => {
        try {
            const { data } = await fetchRef.current();
            setItems(data);
        } catch (err) {
            setError(toMessageRef.current(err));
        }
    }, []);

    useEffect(() => {
        reload();
    }, [reload]);

    function clearAlerts() {
        setError(null);
        setMessage(null);
    }
    
    async function runAction(id: string, action: () => Promise<string>): Promise<boolean> {
        clearAlerts();
        setBusyId(id);
        try {
            setMessage(await action());
            await reload();
            return true;
        } catch (err) {
            setError(toMessageRef.current(err));
            return false;
        } finally {
            setBusyId(null);
        }
    }

    return { items, error, message, busyId, runAction, clearAlerts };
}