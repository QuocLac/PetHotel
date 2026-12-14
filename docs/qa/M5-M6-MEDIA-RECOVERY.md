# Media and navigation corrective review

- Customer-facing room cards no longer carry repeated source badges. A concise catalogue disclosure remains to avoid presenting stock photographs as actual premises.
- Ten known room types resolve to distinct reviewed cover paths when preparation succeeds; built-in photos remain available on failure. Source records and exact hash checks retained.
- Public room image storage and private pet storage are independent from the database backup. Restore scripts copy only missing matching files into marked Staging, never change database records or replace a private pet photo with stock imagery.
- Default Development paths: src/PetHotel.Web/App_Data/uploads/room-catalog and pet-media. If custom roots were used, supply the original approved directory instead.
- Mobile explore menu now ignores touch pointerleave; outside pointer/Escape/native toggling remain. Profile hover retains mouse-specific behavior.
- No migration or DB write. Source review only; build, source downloads, image decoding and live UAT are pending.
