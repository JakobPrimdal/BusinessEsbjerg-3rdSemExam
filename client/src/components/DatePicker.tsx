import { useState } from "react";
import { CalendarIcon } from "lucide-react";
import { cn } from "cn";
import type { Matcher } from "react-day-picker";
import { da } from "react-day-picker/locale";
import { formatDate } from "@/holiday/balance";
import { Button } from "@/components/ui/button";
import { Calendar } from "@/components/ui/calendar";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";

// "2027-05-01" -> a Date at local midnight (new Date("2027-05-01") would be UTC midnight and can show the day before)
export function fromIsoDate(iso: string): Date {
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(y!, m! - 1, d!);
}

// A Date -> "2027-05-01" in local time, the same format as the API's DateOnly
export function toIsoDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, "0");
  const d = String(date.getDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

// Days outside min/max cannot be picked (what min and max did on <input type="date">)
export function outsideRange(min?: string, max?: string): Matcher[] {
  const matchers: Matcher[] = [];
  if (min) matchers.push({ before: fromIsoDate(min) });
  if (max) matchers.push({ after: fromIsoDate(max) });
  return matchers;
}

type DatePickerProps = {
  id?: string; // so <Label htmlFor> still points at the field
  value: string; // "YYYY-MM-DD", or "" when no date is chosen, same as the old <input type="date">
  onChange: (value: string) => void;
  min?: string;
  max?: string;
  placeholder?: string;
  className?: string;
};

// Replaces <input type="date">: a button that shows the Danish date and opens a calendar
export function DatePicker({ id, value, onChange, min, max, placeholder = "Vælg dato", className }: DatePickerProps) {
  const [open, setOpen] = useState(false);
  const selected = value ? fromIsoDate(value) : undefined;
  const thisYear = new Date().getFullYear();

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <Button
          id={id}
          type="button"
          variant="outline"
          className={cn("w-full justify-start font-normal", !value && "text-muted-foreground", className)}
        >
          <CalendarIcon />
          {value ? formatDate(value) : placeholder}
        </Button>
      </PopoverTrigger>
      <PopoverContent className="w-auto p-0" align="start">
        <Calendar
          mode="single"
          locale={da}
          showWeekNumber
          captionLayout="dropdown"
          startMonth={new Date(thisYear - 10, 0)}
          endMonth={new Date(thisYear + 5, 11)}
          formatters={{ formatMonthDropdown: date => date.toLocaleString("da-DK", { month: "short" }) }}
          selected={selected}
          defaultMonth={selected ?? (min ? fromIsoDate(min) : undefined)}
          disabled={outsideRange(min, max)}
          onSelect={date => {
            onChange(date ? toIsoDate(date) : "");
            setOpen(false);
          }}
        />
      </PopoverContent>
    </Popover>
  );
}
