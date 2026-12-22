## Decisions

Keep state inside each Joomla module banner block. Visible banners retain renderable table markup. Hidden banners store their full table in a reserved HTML comment, keeping the card available to Pelican. This keeps state and website output in the same optimistic-concurrency-protected database update and needs no schema migration.

Use Moscow calendar dates. Run on startup, at local midnight and at the configured interval. Apply overdue actions chronologically, with hide winning on equal dates. Consume applied dates atomically. Manual changes preserve pending dates. Saving past dates makes them eligible for the next scan.
