# Blend.BusinessService

This project is the modern business/application logic layer. It references `Blend.DataService` and exposes business-facing contracts to the Blazor app. The legacy `Blend.BuisnessService` project is unchanged.

The initial example is the Broker service:

- `IBrokerService` is the application-facing contract.
- `BrokerService` coordinates with `IBrokerDataService` and maps data records to business models.
- Write operations return `BusinessOperationResult` for a reported unsuccessful operation; reads return `null` when the requested broker does not exist.
- Unexpected data-layer exceptions are not caught or converted into success-shaped results. They propagate to the Blazor application's exception boundary, which logs the exception and presents a safe error page with a request ID.
- The Blazor app registers `IBrokerService` and the underlying Dapper data service in dependency injection.

Broker operations require `ConnectionStrings:BlendData`, separate from `ConnectionStrings:BlendIdentity`. Configure the data connection in User Secrets before calling broker operations. The application can start without this setting; requesting the Broker service reports a configuration error.

## Blend creation backend

`IBlendCreationService` and `IBlendCreationDataService` are registered against BlendData. The Blazor "Create Blend" page (`/Operations/Blend`, seeded by migration `AddCreateBlendMenuItem`, which copies Purchase role grants) covers list, create/edit, delete, lines add/remove (straight line and blend balance) and production/trial enable; blend sheet, trace, stores instructions and download are not yet ported. The page checks blend ownership against the working company before every ID-based call. The business contract uses the data-layer record types directly. Create, delete, and stock allocation operations group their database writes in a transaction. Automatic blend numbers are obtained under a document-row lock; as in the legacy service, creating a blend advances the company document counter even when a manual number is supplied. Removing an allocation requires its eight-byte detail row version and matching blend and stock identities; the stored allocation values are used to restore stock and write logs.

The legacy stock-by-ID method was unimplemented and is not exposed. Quick search returns all available item names because its stored procedure accepts no filter. Box-number lookups, quick search, detail, allocation and several mutation procedures do not enforce company ownership; callers must enforce company authorization and ownership before use. They are not safe to expose directly as multi-company endpoints. Procedure signatures were checked against the configured development database; the older SQL snapshot is not authoritative for this service.

## Reject lines and tea collection

- `RejectLineService` normalizes searches, applies the legacy reject rules (nonzero packs, reason, packs <= available, qty <= min(packs x net weight, stock qty), 2 decimals) and returns `BusinessOperationResult`; stale-line errors become failures.
- `TeaCollectionService` normalizes `all`/`~` searches, parses `CN` note numbers, requires a date when marking received, and validates store location (<= 10 chars).
- Collection procedures have no company parameter, so there is no tenant isolation yet; restrict access at the page/permission level. No UI is built for either service yet.
