# Stage 3A — Admin finance registry

## Survey (before)
- Three separate destinations: online receipts, stay transfer queue and independent Spa transfer queue.
- Online list is paged but has no search, customer name, service/method/date filters or consolidated refund queue.
- Existing command pages have evidence confirmation and idempotent write boundaries. Retain those writers.
- Estimate from source, not browser rendering: 5.5/10.

## Implemented
- Single Admin sidebar entry `/Admin/Finance`; existing deep links remain valid.
- Read-only rows for stay receipts/refunds, independent Spa receipts/refunds and non-simulated online receipts/refunds. Legacy SANDBOX ledger entries and local simulations excluded.
- Status cards count transactions, not revenue. Counts reflect search/date/service/method; task selection changes the row subset.
- Search by customer, order label, transaction/reference code or exact GUID. Local VN calendar dates; 25 rows/page, first 100 pages per filter.
- Detail actions link to original authorized command page. No migration, new payment writer or provider request.

## Đối chiếu staging 26/11/2026

Admin mở được `/Admin/Finance`, tìm theo mã giao dịch Spa Sandbox đã thực hiện và thấy đúng một khoản thu 230.000 ₫ ở trạng thái **Đã xác nhận**. Liên kết mở được **Chi tiết giao dịch**. Phân trang, các biên ngày và đối soát hoàn tiền còn trong ma trận QA. Xem [Báo cáo QA cuối M5–M6](M5-M6-FINAL-QA-20261126.md).

## Ma trận nghiệm thu
1. Admin only; Customer and Staff denied.
2. Seed a stay cash receipt, transfer pending, refund request, independent Spa cash/transfer, online receipt/refund; each shows once in correct category.
3. A local simulation and legacy SANDBOX ledger row must not appear.
4. Date boundaries at midnight Vietnam, search, filters, status counts and pagination (including equal timestamps).
5. Open a transaction and return to registry; existing receipt and refund workflows must still work.
6. Desktop/mobile, keyboard focus, table horizontal scroll and no duplicate active sidebar links.
7. Review database query plans/performance with a larger fixture before treating the registry as a reporting system.
