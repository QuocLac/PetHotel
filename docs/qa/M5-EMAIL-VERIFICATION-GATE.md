# Customer email verification — QA_PENDING

- Staging/Production require verified customer email for password sign-in and existing sessions; Development without configured mail retains offline behavior.
- Google enrollment already sets EmailConfirmed. A previously linked subject can confirm a matching verified email. No auto-link based only on address.
- Registration without an operationally configured queue is rejected when the policy requires verification. Existing accounts cannot bypass the policy by disabling mail.
- Public resend uses antiforgery, IP and normalized-email rate limits, generic response, active customer check and a two-minute DB deduplication window.
- Existing unverified customers must request confirmation; no mass update. Staff/Admin unaffected. No migration.
- HTTP regression tests cover controller behavior with fake account service. Real SQL policy, SMTP and browser verification still require UAT.
- Test new password registration, no session before confirmation, Mailtrap link, one-use/expired token, sign-in afterward, resend without account enumeration, old sessions, password reset, Google, Staff/Admin.
