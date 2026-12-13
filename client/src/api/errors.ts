import type { HttpResponse } from "./Api";

type Problem = { status?: number; detail?: string };

const danish: Record<string, string> = {
  "Invalid username or password": "Forkert brugernavn eller adgangskode",
  "Username is already taken": "Brugernavnet er allerede taget",
  "Username must be at least 3 characters": "Brugernavnet skal være mindst 3 tegn",
  "Username can be at most 30 characters": "Brugernavnet må højst være 30 tegn",
  "Password must be at least 7 characters": "Adgangskoden skal være mindst 7 tegn",
  "User not found": "Brugeren blev ikke fundet",
  "It is not possible to create more users with the selected role": "Der kan ikke oprettes flere brugere med den angivne rolle."
};

export function errorMessage(e: unknown): string {
  // fetch itself failed (server down, CORS, no network)
  if (e instanceof TypeError) return "Kunne ikke kontakte serveren";

  const res = e as HttpResponse<unknown, Problem>;
  const detail = res?.error?.detail;
  if (detail && danish[detail]) return danish[detail];

    // The server sends Danish messages for validation, not found and login errors
    if (detail && (res?.status === 400 || res?.status === 401 || res?.status === 404)) return detail;
  
    // 401/403 from [Authorize] come without a body
  if (res?.status === 401) return "Din session er udløbet. Log ind igen.";
  if (res?.status === 403) return "Du har ikke adgang til dette";

  return "Noget gik galt. Prøv igen.";
}

export function httpStatus(e: unknown): number | undefined {
  return (e as { status?: number })?.status;
}

// RuleSets

const ruleSetDanish: Record<string, string> = {
  "No HolidayRuleSets exists.": "Der findes ingen regelsæt endnu",
  "No date was specified.": "Vælg en dato",
  "RuleSet for the specified date doesn't exist.": "Der findes intet aktivt regelsæt for den dato",
  "Weeks 1-5 earning rate cannot be negative.": "Optjeningssatsen for uge 1-5 må ikke være negativ",
  "Week 6 earning rate cannot be negative.": "Optjeningssatsen for uge 6 må ikke være negativ",
  "Maximum transfer days must be between 0 and 5.": "Maks. overførselsdage skal være mellem 0 og 5",
  "Sick waiting days cannot be negative.": "Sygedage uden erstatningsferie må ikke være negative",
  "Employee notice period cannot be negative.": "Varsel for hovedferie må ikke være negativt",
  "Employer notice period cannot be negative.": "Varsel for anden ferie må ikke være negativt",
};

const ruleSetNames: Record<string, string> = {
  "Weeks 1-5 earning period": "Uge 1-5 optjeningsperiode",
  "Week 6 earning period": "Uge 6 optjeningsperiode",
  "Weeks 1-5 usage period": "Uge 1-5 brugsperiode",
  "Week 6 usage period": "Uge 6 brugsperiode",
  "Main holiday start": "Hovedferie start",
  "Main holiday end": "Hovedferie slut",
  "Weeks 1-5 transfer deadline": "Uge 1-5 overførselsfrist",
  "Week 6 transfer deadline": "Uge 6 overførselsfrist",
};

const ruleSetReasons: Record<string, string> = {
  "year offset must be between 0 and 100": "år-offset skal være mellem 0 og 100",
  "month must be between 1 and 12": "måneden skal være mellem 1 og 12",
  "invalid day for the selected month": "ugyldig dag for den valgte måned",
  "start date must be before or equal to end date": "startdatoen skal ligge før eller på slutdatoen",
};

function translateRuleSet(detail: string): string | null {
  if (ruleSetDanish[detail]) return ruleSetDanish[detail];

    const [, name, reason] = detail.match(/^(.+): (.+)\.$/) ?? [];
    if (name && reason && ruleSetReasons[reason]) return `${ruleSetNames[name] ?? name}: ${ruleSetReasons[reason]}`;
  
    if (detail.startsWith("ValidFrom must be later")) {
    return "Gyldig fra ligger for tidligt - der findes allerede et aktivt regelsæt med en senere startdato";
  }

  if (detail.startsWith("Cannot activate rule set")) {
    return "Kan ikke aktiveres: der findes allerede et aktivt regelsæt med samme startdato. Deaktivér det først.";
  }

  if (/^Ruleset with id: .* (was )?not found\.$/.test(detail)) return "Regelsættet blev ikke fundet";

  return null;
}

export function ruleSetErrorMessage(e: unknown): string {
  const detail = (e as HttpResponse<unknown, Problem>)?.error?.detail;
  if (detail) {
    const translated = translateRuleSet(detail);
    if (translated) return translated;
    // Unknown backend validation error -> show error
    if (httpStatus(e) === 400) return detail;
  }
  return errorMessage(e);
}


// Closed days

const closedDayDanish: Record<string, string> = {
  "Name is required.": "Navn er påkrævet",
  "Name cannot be longer than 200 characters.": "Navnet må højst være 200 tegn",
  "Type is not a valid closed day type.": "Typen er ikke gyldig",
  "RecurringUntil can only be set when IsRecurring is true.": "Slutdato kan kun angives, hvis lukkedagen gentages hvert år",
  "RecurringUntil must be on or after Date.": "Slutdatoen skal ligge på eller efter datoen",
  "A closed day of this type already exists on this date.": "Der findes allerede en lukkedag af denne type på datoen",
};

export function closedDayErrorMessage(e: unknown): string {
  const detail = (e as HttpResponse<unknown, Problem>)?.error?.detail;
  if (detail) {
    if (closedDayDanish[detail]) return closedDayDanish[detail];
    if (/^Closed day with id .* (was )?not found$/.test(detail)) return "Lukkedagen blev ikke fundet";
    // Unknown backend validation error -> show it
    if (httpStatus(e) === 400) return detail;
  }
  return errorMessage(e);
}


// Holiday

export function holidayErrorMessage(e: unknown): string {
    const status = httpStatus(e);
    const detail = (e as HttpResponse<unknown, Problem>)?.error?.detail;
    if (detail && (status === 400 || status === 404)) return detail;
    return errorMessage(e);
}


// Holiday transfer

const transferDanish: Record<string, string> = {
  "The holiday account was not found": "Feriekontoen blev ikke fundet",
  "The holiday account was not found or does not belong to the employee": "Feriekontoen blev ikke fundet",
  "Only the 5th and 6th weeks of holiday can be transferred": "Kun 5. og 6. ferieuge kan overføres",
  "The holiday account is not open for transfers": "Feriekontoen er ikke åben for overførsler",
  "Documentation of the written agreement is required": "Du skal angive den skriftlige aftale",
  "The written agreement reference must not exceed 500 characters": "Henvisningen til aftalen må højst være 500 tegn",
  "The agreement date must not be in the future and must be within the transfer deadline": "Aftaledatoen må ikke ligge i fremtiden og skal være inden overførselsfristen",
  "The agreement to transfer the 5th week of holiday must be made after the holiday period has ended": "Aftalen om at overføre 5. ferieuge skal indgås, efter ferieåret er slut",
  "The number of hours must be positive and have no more than two decimal places": "Timer skal være positive og have højst to decimaler",
  "The holiday account does not have sufficient remaining balance for the transfer": "Feriekontoen har ikke timer nok til overførslen",
  "The total transfer exceeds the maximum number of days allowed by the holiday rule set": "Den samlede overførsel overstiger det antal dage, regelsættet tillader",
  "No applicable work schedule was found for the employee": "Der blev ikke fundet en gældende arbejdstid for medarbejderen",
  "The applicable holiday rule set for the holiday account could not be found": "Det gældende regelsæt for feriekontoen blev ikke fundet",
  "Holiday transfers are not enabled in the applicable rule set": "Overførsel af ferie er ikke slået til i det gældende regelsæt",
  "The holiday transfer request was not found": "Overførselsanmodningen blev ikke fundet",
  "Only pending holiday transfer requests can be approved or denied": "Kun ventende anmodninger kan godkendes eller afvises",
  "A reason is required when denying a holiday transfer request": "Du skal skrive en begrundelse, når du afviser",
  "The denial reason must not exceed 500 characters": "Begrundelsen må højst være 500 tegn",
  "The next holiday period is already closed and cannot receive the transfer": "Næste ferieperiode er allerede lukket og kan ikke modtage overførslen",
  "No active holiday rule set was found for the next holiday period": "Der findes intet aktivt regelsæt for næste ferieperiode",
};

export function transferErrorMessage(e: unknown): string {
  const detail = (e as HttpResponse<unknown, Problem>)?.error?.detail;
  if (detail && transferDanish[detail]) return transferDanish[detail];
  return holidayErrorMessage(e);
}