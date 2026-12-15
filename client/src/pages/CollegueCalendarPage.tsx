import { useEffect, useState } from "react";
import { ChevronLeft, ChevronRight } from "lucide-react";
import type { HolidayCalendarEntryDTO } from "@/api/Api";
import { api } from "@/api/client";
import { holidayErrorMessage } from "@/api/errors";
import { todayIso } from "@/holiday/balance";
import { MONTH_NAMES, WEEKDAY_NAMES, entriesOn, monthGrid, monthRange } from "@/holiday/calendar";
import { PageAlerts } from "@/components/PageAlerts";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";

export function CollegueCalendarPage() {
    const now = new Date();
    const [year, setYear] = useState(now.getFullYear());
    const [month, setMonth] = useState(now.getMonth()); // 0 = januar
    const [entries, setEntries] = useState<HolidayCalendarEntryDTO[] | null>(null);
    const [error, setError] = useState<string | null>(null);

    // Fetch the holiday for the shown month every time the month changes
    useEffect(() => {
        let ignore = false; // drop the answer if the user already clicked to another month
        const { from, to } = monthRange(year, month);
        setEntries(null);
        setError(null);

        api.holiday
            .holidayGetTeamCalendar({ from, to })
            .then(res => { if (!ignore) setEntries(res.data); })
            .catch(err => { if (!ignore) setError(holidayErrorMessage(err)); });

        return () => { ignore = true; };
    }, [year, month]);

    function changeMonth(step: number) {
        const date = new Date(year, month + step, 1);
        setYear(date.getFullYear());
        setMonth(date.getMonth());
    }

    const today = todayIso();

    return (
        <div className="w-full max-w-5xl space-y-6">
            <div>
                <h1 className="text-2xl font-semibold">Feriekalender</h1>
                <p className="text-muted-foreground">
                    Se hvornår du og dine kolleger holder ferie.
                </p>
            </div>

            <PageAlerts error={error} />

            <div className="flex items-center justify-between">
                <Button variant="outline" size="icon" onClick={() => changeMonth(-1)} aria-label="Forrige måned">
                    <ChevronLeft />
                </Button>
                <h2 className="text-lg font-medium capitalize">
                    {MONTH_NAMES[month]} {year}
                </h2>
                <Button variant="outline" size="icon" onClick={() => changeMonth(1)} aria-label="Næste måned">
                    <ChevronRight />
                </Button>
            </div>

            {!entries && !error && <p className="text-muted-foreground">Henter kalender…</p>}

            {entries && (
                <Card>
                    <CardContent className="overflow-x-auto">
                        <div className="grid min-w-[640px] grid-cols-7 gap-1">
                            {WEEKDAY_NAMES.map(name => (
                                <div key={name} className="py-1 text-center text-xs font-medium text-muted-foreground">
                                    {name}
                                </div>
                            ))}

                            {monthGrid(year, month).flat().map((day, i) => {
                                if (!day) return <div key={`empty-${i}`} />;

                                const isWeekend = i % 7 >= 5;
                                const away = entriesOn(entries, day);

                                return (
                                    <div
                                        key={day}
                                        className={[
                                            "min-h-24 rounded-md border p-1 text-xs",
                                            isWeekend ? "bg-muted/50" : "",
                                            day === today ? "border-primary" : "",
                                        ].join(" ")}
                                    >
                                        <div className="mb-1 text-right font-medium">{Number(day.slice(8))}</div>
                                        {away.map(e => (
                                            <div
                                                key={`${e.username}-${e.startDate}`}
                                                title={e.status === "pending" ? "Afventer godkendelse" : "Godkendt ferie"}
                                                className={[
                                                    "mb-0.5 truncate rounded px-1",
                                                    e.isMine ? "bg-primary text-primary-foreground" : "bg-secondary",
                                                    e.status === "pending" ? "opacity-60 italic" : "",
                                                ].join(" ")}
                                            >
                                                {e.isMine ? "Mig" : e.username}
                                            </div>
                                        ))}
                                    </div>
                                );
                            })}
                        </div>
                    </CardContent>
                </Card>
            )}

            {entries && entries.length === 0 && (
                <p className="text-muted-foreground">Ingen holder ferie i denne måned.</p>
            )}

            <div className="flex gap-4 text-xs text-muted-foreground">
                <span><span className="mr-1 inline-block size-3 rounded bg-primary align-middle" />Din ferie</span>
                <span><span className="mr-1 inline-block size-3 rounded bg-secondary align-middle" />Kolleger</span>
                <span className="italic opacity-60">Kursiv = afventer godkendelse</span>
            </div>
        </div>
    );
}