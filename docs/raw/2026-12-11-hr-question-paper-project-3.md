# HR module · Project question paper

---

## Project 3

### Fleet and HR letters

For: Fleet managers, HR officers and drivers · project-3  

#### The brief

Acme Logistics: 80 trucks, 110 drivers, three client companies, one depot. Last month a truck left with an expired licence and expired insurance; the police stopped it and the client threatened to leave. Warning letters are handwritten, late, sometimes doubled, and English only, though half the drivers read Bangla. The drivers' phone app logs two trips when the signal drops.

The operations director asks for four things: no unsafe trip, reliable trips on a bad network, letter rules HR can change without a release, and no data crossing between client companies.

#### Your task

Build the backend for Acme Logistics: a REST API with a database and a versioned mobile API for drivers. No mobile app.

#### What they ask for

01 An expired licence, registration or insurance blocks assignment and trip start, in Dhaka time.
02 Trips through a versioned mobile API; a retry never makes a second trip.
03 Every record belongs to one client company, and no company sees another's.
04 HR rules saved as data send a letter once per cool-down, in the driver's language, retried if mail fails.
05 A dry run of any rule, sending nothing.
06 Templates are text and never run as code.

#### How it should feel to use

- The API is the product. Errors a phone can show as they are, one call per screen, Swagger with examples.
- Letters correct in both languages; a dry run HR can read and act on.

#### You decide

- What "expires today" means.
- How a rule is written, validated and kept from clashing with another.
- How long the cool-down is, and what counts as the same letter.
Write the choice and the reason in your SRS.

#### Not in scope

A mobile app, GPS tracking, fuel, maintenance, bulk downloads.

Read the detailed spec: file:///Users/bs01616/app/docker/www/bs23/lnd-gh-actions-checker/docs/read.html?doc=modules-hr-projects-project-3-brief
