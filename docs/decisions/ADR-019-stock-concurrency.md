# ADR-019: Stock Concurrency

**Status:** Accepted

## Context

Every change to stock read the quantity, changed it in memory and saved the new number, with nothing stopping two
requests doing that at once:
- **Overselling.** Two shoppers for the last unit both read 1, both pass the "enough stock?" check, and both orders
  are saved. A ticket release (ADR-017's event stores) is exactly this: many shoppers for a few items at one moment.
- **Lost updates.** Two changes to the same row overwrite each other. For example, the shopper's "cancelled
  payment" page and the unpaid-order job can release the same order at once, and a new order can land between an
  admin loading and saving a stock number.

The paths that change stock:

| Path | Change |
|---|---|
| `OrderService.CreateOrderAsync` (checkout; PayFast orders reserve stock here, before payment) | `-= quantity` |
| `OrderService.UpdateOrderStatusAsync`, cancelling (admin, `PaymentService.ReleaseUnpaidAsync`, `UnpaidOrderExpiry`) | `+= quantity` |
| `OrderService.UpdateOrderStatusAsync`, reopening a cancelled order | `-= quantity` after a check |
| `InventoryService.UpdateStockAsync` (admin) | `= n` |

## Decision

**1. Postgres `xmin` as a row version on `Inventory`.**
- `Inventory.Version` (`uint`) is mapped with `IsRowVersion()`, which Npgsql maps to Postgres's `xmin` system column.
  It changes on every update of the row, so there's no column of our own to keep up to date. The migration adds no SQL
  for it.
- Every save that changes stock now carries `WHERE xmin = <what was read>`. A save based on an older read changes
  nothing and EF throws `DbUpdateConcurrencyException`. Each path saves the order and its stock changes in one
  `SaveChanges`, so a lost race undoes all of it.
- This covers all four paths at once, with the existing EF code and no raw SQL, in the same way `OneTimeToken.UsedAt`
  (ADR-012) and the marketing recipient `Status` (ADR-018) use concurrency tokens.

**2. Orders and status changes retry from a fresh read.**
- On a clash, `OrderService` clears the change tracker (`IAppDbContext.ClearChangeTracker()`), waits a short random
  time (5 ms up to 20 ms × attempt) and runs the whole operation again, up to 8 attempts.
- The retry re-reads and re-checks stock. An order that only clashed with another sale goes through, and one that
  lost the last unit is refused as sold out.
- A retried cancel also re-reads the order. If someone else cancelled it in the meantime, it gives nothing back twice.
- The random wait and the number of attempts are for bursts: each clash has one winner, so 20 shoppers for 10 units
  need several rounds. With 3 attempts and no wait, a burst could answer "busy" while stock was still left.

**3. Admin "set stock" doesn't retry.** It sets an exact number. Writing it again after a clash would undo the order
that just took stock, so it answers 409 and the owner reloads.

**4. One 409 for every stock shortfall.** `StockConflictException` (Application) maps to `409 Conflict` on
`POST /api/orders`, `PUT /api/orders/{id}/status`, `PUT /api/inventory/{id}` and
`POST /api/payments/orders/{id}/release`. The shopper sees the same message whether stock was short from the start
or went while they checked out:
- "Sorry, Linen Shirt (Black / M) just sold out."
- "Sorry, only 2 of … left."

Before, too little stock gave a 400 that showed the SKU.

**5. A database backstop.** `CHECK ("Quantity" >= 0)` on `Inventories`. The migration first sets any negative row to
0, since a row that oversold earlier would stop the constraint being added.

## Consequences

- A stock row takes one write at a time. At beta volumes the retries cost milliseconds. A very hot item could still
  answer "Lots of people are ordering this right now. Please try again." after 8 clashes, which is better than
  overselling.
- The losing shopper never reaches PayFast: stock is reserved when the order is created, before the redirect.
- Two orders with a **new** email at the same moment can still collide on the customers table's unique email index
  (an existing gap, unrelated to stock).
- The admin stock form still saves whatever number was on screen when it was loaded. The 409 only covers a clash
  inside the save itself, not a page left open for minutes. Sending the row version with the form would close that,
  if it ever matters.

## Alternatives considered

- **A conditional update** (`UPDATE … SET "Quantity" = "Quantity" - n WHERE … AND "Quantity" >= n`, via
  `ExecuteUpdateAsync`). It's atomic with no false clashes, but:
  - It runs outside `SaveChanges`, so the order insert and each line's update need an explicit transaction that
    `IAppDbContext` doesn't offer.
  - It skips the `SaveChanges` store-stamping guard.
  - The EF InMemory provider behind the unit tests doesn't support it.
  - Cancel, reopen and admin set would each need their own SQL, or they'd still overwrite each other.
- **Row locks** (`SELECT … FOR UPDATE`). Raw SQL in the Application layer, and the same transaction problem.
- **Serializable transactions.** These also fail and retry under contention, without saying which row clashed, and
  they change the isolation of every query in the request.
