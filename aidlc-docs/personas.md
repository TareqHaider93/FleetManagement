# Personas — Fleet and HR Letters

BMAD agent: Sally, the UX Designer

## Operations director — Priya

Runs the depot across three client companies. Wants no unsafe trip on the road, trips that survive
a bad network, letter rules HR owns without a release, and no client's data crossing into another.
Judges the system by incidents that did not happen.

**Uses:** dashboards and reports, rarely the API directly.
**Needs:** confidence that compliance is enforced at the point of assignment and trip start.

## Fleet manager — Rahim

Assigns trucks and drivers to trips, all day. Cares that an expired document stops the assignment
*before* the truck is loaded, and that the refusal names the document so he can act.

**Uses:** the REST API, several calls per screen.
**Needs:** clear, actionable errors; pagination over long driver and truck lists.

## HR officer — Nasrin

Owns the warning letter policy. Writes rules, sets how often a driver is chased, and previews
what a rule would send before letting it loose. Works in Bangla and English.

**Uses:** the rule and template APIs, and the dry run.
**Needs:** to change policy without waiting for a deployment; to read a dry run and act on it.

## Driver — Karim

Reads Bangla more fluently than English. Receives warning letters and starts trips from a phone
that loses signal.

**Uses:** the versioned mobile API.
**Needs:** one call per screen; errors he can read on a small screen; a retried tap not to become
two trips; letters in his own language.

## Client company representative — Farhana

Represents one of the three client companies. Expects to see their trucks, drivers and trips, and
nothing belonging to the other two.

**Uses:** read-only reporting over their own company's data.
**Needs:** certainty that their data is isolated and that they cannot see another's.
