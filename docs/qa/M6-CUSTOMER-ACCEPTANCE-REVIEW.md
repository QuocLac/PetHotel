# M6 customer acceptance review — 2026-11-26

Đã kiểm tra trên staging một lần gửi yêu cầu Spa, một lần phân công và một khoản thanh toán VNPay Sandbox. Các ca cần kiểm tra tiếp nằm trong [Báo cáo QA cuối M5–M6](M5-M6-FINAL-QA-20261126.md).

Scope: public /Grooming approved and restored at cbc6c96; do not redesign. Customer booking, appointment list/detail, settlement copy only. No migration.

## Findings and changes
- Booking compatibility: check species, coat, weight range, max six selections, one package and no component duplicates before quote. Server remains authoritative. Existing choices never silently removed on pet change. Client rules do not attempt to replace scheduling duration limit.
- Booking steps, date range, selected-service summary, sticky quote panel, 20-minute quote expiry and no-payment-before-confirmation explanation.
- Recover verified owner selections from expired signed quote or invalid slot, never reuse another customer's proof or expired price.
- Customer appointment progress uses actual status, separate exceptional states and linked-hotel settlement, clear next action and pending change / proposal notice.
- Bản sửa bổ sung chín ảnh minh họa theo từng dịch vụ/gói. Trang `/Grooming` giữ bố cục đã duyệt và dùng ảnh minh họa tương ứng.
- Online balance / refund logic remains unchanged. Interrupted handover is a separate operational exception; verify outstanding liability remains visible and no double receipt.
- Source layout uses Areas, shared Razor partial, Models/Grooming, wwwroot CSS and JS; no business rule changes to controllers beyond proof recovery. Existing operator script untouched.

## Acceptance gates
1. Build current HEAD; all targeted tests pass, confirm SQL integration not skipped.
2. SP-01: customer selects eligible services, one package, no duplicate component; invalid selections show clear reason; date range 90 days; modal retains inputs; expired quote preserves own selections and needs requote; quote prices match server; no slot requires explicit new date.
3. SP-02..10: real role-separated fixture, assign, move/cancel, receive, start, photos, extra service proposal, close, handover, interrupted, linked stay and refunds. Verify customer journey matches actual state.
4. PAY-12/13: confirmed gateway receipt, net balance, refund source and repeated callback; no double collection; sandbox only.
5. Responsive browser 1440/1280/390, keyboard and focus, images, no overflow, JS errors, inspect public catalog unchanged.
6. Run Admin finance tests and payment regression from prior release gate. Staging access must be restricted because demo role passwords are shared.
7. No acceptance while P0/P1 defects or missing critical evidence remain. Record actual PASS/FAIL/BLOCKED, fixture IDs and tested commit. Human makes merge decision.
