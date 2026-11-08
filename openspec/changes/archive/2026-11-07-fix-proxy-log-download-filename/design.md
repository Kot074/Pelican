# Design

The Serilog file sink is configured with `Logs/log_.txt` and daily rolling. Its actual dated filename uses a hyphen between the base name and date (`Logs/log-yyyyMMdd.txt`). Proxy file download lookup must use `log-{date:yyyyMMdd}.txt`.

The API continues accepting the existing `yyyy-MM-dd` route date. The change does not alter response status semantics, content type, authorization, or retention.