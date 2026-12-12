# A template renders in the driver's language

BMAD agent: Sofia, the Product Owner

**Story 11.** As a driver, I want a letter in my own language, so that I understand what is wrong.

**Epic.** E4 &nbsp;·&nbsp; **Slice.** V4 &nbsp;·&nbsp; **Requirements.** R8

## Acceptance criteria

- **AC11.1** — Given a template with English and Bangla text, when a letter is rendered for an English-speaking driver, then the English text is used.
- **AC11.2** — Given the same template, when a letter is rendered for a Bangla-speaking driver, then the Bangla text is used.
- **AC11.3** — Given a template that has only one language, when it is saved against a rule, then the rule is rejected, because a rule must be able to render in both languages.
- **AC11.4** — Given a rendered letter, when it is printed or sent, then the text is correct in that language, with no leftover placeholder.

## Proven by

- **QA-13** — AC11.1
- **QA-13** — AC11.2
- **QA-12** — AC11.3
- **QA-13** — AC11.4

Each criterion above is proved by the test named beside it, so a failure says which rule broke.
