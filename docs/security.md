# Security model and verification limits

## Identity and access

ASP.NET Core Identity stores salted password hashes (PBKDF2 with HMAC-SHA512 and 220,000 iterations). A password has 15–128 characters without composition rules. It is refused when it is guessed first: when it is on the bundled list of common passwords, repeats one piece, or has fewer than eight characters besides the person's own name, e-mail address and the name of the site. Browser sessions use an HttpOnly cookie, an eight-hour lifetime, SameSite=Lax and, outside Development/Testing, Secure with the `__Host-` prefix. Signing out changes the account's security stamp, which ends the session on every device. Set `AllowedHosts` to the public host names in production; the server logs a warning while it accepts any host. The browser stores no session token in localStorage. Every unsafe API method, including login and registration, validates an ASP.NET antiforgery token supplied in a header. The token comes with the id of its account: tabs share the session cookie, so a tab that shows another person asks to sign in again instead of saving into the wrong account. Authentication failures use one generic response. Five failed credentials lock an account for fifteen minutes; IP rate limits additionally constrain authentication (40 requests per five minutes) and general API traffic (300 requests per minute); all IPv6 addresses of one /64 network share a budget. Both limits are set under `RateLimits` (`RateLimits__AuthPerFiveMinutes`, `RateLimits__RequestsPerMinute`), and a rejected request carries a `Retry-After` that matches its window.

The server determines the current user from the session. Resource queries bind that user to the actual enrollment, course, submission or ticket. Student registration cannot assign staff privileges. Administrators cannot remove their own access. Changing privileges, disabling an account or changing its password invalidates old security stamps; cookies are checked on every request. Staff who own live courses must have those courses reassigned or archived before losing staff access.

Production must use HTTPS and persist Data Protection keys in a directory restricted to the application identity. Behind a TLS-terminating proxy, configure the single trusted proxy IP with `ReverseProxy__Address`; arbitrary forwarded headers are not trusted. Rate limits are in-process and are appropriate for the documented single-instance deployment. A multi-instance deployment needs shared throttling and keys.

## Content and data

The API uses explicit DTOs and bounded server validation. EF Core parameterizes queries; the few raw row-lock queries use parameterized interpolated SQL. Unique indexes and row locks protect enrollment, attempt retries and certificate issuance. Published curricula require complete modules and ten-question assessments. Content is locked after approved enrollment. Quiz answers are omitted from pre-submission responses. Every learner gets the options in an order of their own, derived from a hash of the enrollment and the texts, and answers with the place on the page, so neither the network response nor the answers of another learner point at the right option. The bundled courses are public in this repository, answers included; keep the programmes of real courses out of it. A failed attempt returns only its score; correct options and explanations are returned only after a passing attempt, so a learner cannot copy the answers revealed by a previous failure. Attempts are kept without overwriting history. Score-only feedback still allows slow guessing by comparing scores, which the 60-second pause and the daily limits of 10 module and 5 final attempts constrain.

React renders text normally; Markdown does not enable raw HTML. No submitted code is executed. The Content Security Policy allows scripts, styles, images and fonts only from the application itself, without inline code, and disables embedded objects and framing. HSTS lasts one year, and only the public page and its assets are compressed, never an answer of the API. Media is stored outside the public web root with generated names. Reads verify course ownership or approved enrollment and support byte ranges. Uploads verify signatures, bound size and count, reject SVG/HTML, require video text alternatives and accept only PNG/JPEG/WebP/MP4/WebM. This is a format gate, not malware scanning or full media transcoding. Configure storage quotas and operational scanning if accepting files from a wider staff population. Original filenames are never used as filesystem paths.

No request bodies, passwords, tokens or submitted answers are deliberately logged. Database sensitive-data logging is off. Production failures return generic messages and a trace identifier. Backups contain private information and require access control, encryption, retention and restore testing. Public certificate lookup requires a random UUID and reveals only the certificate snapshot, never email or submitted work.

## Dependency checks

Dependencies are locked and updated by hand; every update passes the locked restores, the audits and the CI checks described below.

Run `node scripts/audit-dependencies.mjs` and the NuGet audit commands in the README. The npm check audits production and development dependencies, and any reported advisory fails verification.

The audit does not constitute a penetration test, guarantee absence of vulnerabilities, or scan the deployed host. Package databases may change after a successful run. Docker base images and the production operating system need their own ongoing patching and image scan. SharpMind does not provide MFA, email confirmation, self-service password reset, automated data erasure, payment processing or a managed video CDN.

## Reference guidance

- [OWASP Authentication Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html)
- [OWASP Authorization Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html)
- [ASP.NET Core antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)
- [ASP.NET Core Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/introduction?view=aspnetcore-10.0)
