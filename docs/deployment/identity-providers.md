# Identity providers: Keycloak, Microsoft Entra ID, AD FS

Decision 22 requires sign-in with JWT (local users), OIDC and an explicit no-auth demo mode. This guide covers OIDC
for three identity providers. The settings are configuration only; no code changes per provider.
Settings reference: [configuration-reference.md §2](../technical/configuration-reference.md#2-authentication--api-section-mdmsauth).

| Provider | Status (2026-12-21) | Evidence |
|---|---|---|
| Keycloak 26.4 | **PASS**: browser authorization code with PKCE, API accepted the token | [release evidence §4](../project/evidence/release-2026-12-21.md#4-oidc-with-keycloak) |
| Microsoft Entra ID | Claim mapping unit-tested (v1 and v2 token shapes). Runtime **BLOCKED**: no test tenant | `IdentityProviderClaimTests` |
| AD FS (2016 or later) | Claim mapping unit-tested. Runtime **BLOCKED**: no test farm | `IdentityProviderClaimTests` |

## How OIDC works in MDMS

- The web application signs in with **authorization code and PKCE**, as a public client with no client secret. It
  reads `authority`, `clientId` and `scopes` from `GET /api/v1/auth/config`.
- The API validates the **access token**:
  - signature and issuer come from the provider's discovery document;
  - the audience must be `Audience`, `ClientId` or one of `AdditionalAudiences`;
  - `ValidIssuers` adds further accepted issuers.
- The user name comes from the first present claim in `UsernameClaim`, and the stable subject from `SubjectClaim`.
- **Roles are not taken from the token.** A user signing in for the first time is created as an `SSO` user with no
  roles (ASSUMPTION Q-16). An administrator assigns roles on the Users screen. Until then the user is signed in but
  every API call is refused with 403.
- Users with `auth_source = LOCAL` cannot sign in through OIDC, and `SSO` users cannot use the local password sign-in.

## Settings per provider

| Setting (`Mdms:Auth:…`) | Keycloak | Microsoft Entra ID | AD FS |
|---|---|---|---|
| `Mode` | `Oidc` | `Oidc` | `Oidc` |
| `Authority` | `https://<host>/realms/<realm>` | `https://login.microsoftonline.com/<tenant-id>/v2.0` | `https://<adfs-host>/adfs` |
| `ClientId` | `mdms-web` (public client) | Application (client) ID of the SPA registration | Client ID of the native/public application in the application group |
| `Audience` | `advansys-mdms-api` | Application ID URI of the API, for example `api://mdms` | Relying-party identifier of the Web API, for example `https://mdms.example/api` |
| `Scopes` | `openid profile email` | `openid profile email api://mdms/access` | `openid profile email allatclaims https://mdms.example/api/user_impersonation` (as configured in the group) |
| `UsernameClaim` | `preferred_username` | `preferred_username,upn,unique_name` | `upn,unique_name,winaccountname` |
| `SubjectClaim` | `sub,oid` (default) | `oid,sub` | `sub,nameid` |
| `AdditionalAudiences` | `account` (default) | empty | empty |
| `ValidIssuers` | — | — (v2 issuer comes from the metadata) | `http://<adfs-host>/adfs/services/trust` |
| `MetadataAddress` | — | — | — (or `https://<adfs-host>/adfs/.well-known/openid-configuration`) |
| `RequireHttpsMetadata` | `true` (`false` only for local Keycloak over HTTP; refused in Production) | `true` | `true` |

All values are plain strings; list settings are comma-separated, and an empty value means none. Environment-variable
form, for example: `Mdms__Auth__Mode=Oidc`, `Mdms__Auth__UsernameClaim=upn,unique_name`,
`Mdms__Auth__ValidIssuers=http://adfs.example/adfs/services/trust`, `Mdms__Auth__AdditionalAudiences=` (empty: Entra ID, AD FS).

### Microsoft Entra ID registration

1. Register an **API** application. Set the Application ID URI (`api://mdms`) and add a delegated scope `access`.
   Set `accessTokenAcceptedVersion` to `2` in the manifest, so access tokens carry `preferred_username` and the v2
   issuer. With v1 tokens the mapping falls back to `upn`.
2. Register a **single-page application** with the redirect URI `https://<mdms-host>/auth/callback` and the
   post-logout URI `https://<mdms-host>/sign-in`. Grant it the delegated permission `api://mdms/access`.
3. Optional: add the optional claim `upn` to the access token.

### AD FS application group

1. Create an application group with a **native application** (public client, redirect URI
   `https://<mdms-host>/auth/callback`) and a **Web API** whose identifier is the `Audience`.
2. Issuance transform rules for the Web API: pass through **UPN** (`upn`) and **Name ID**. Optionally pass through
   `unique_name`.
3. Grant the native application the `openid`, `profile`, `email` and `allatclaims` scopes on the Web API.
4. AD FS access tokens carry the issuer `http://<adfs-host>/adfs/services/trust`. Put it in `ValidIssuers`.

## Test script (run once per provider)

Prerequisites: a test user in the provider, an MDMS administrator account, and the API in `Oidc` mode with the
settings above.

| # | Step | Expected result |
|---|---|---|
| 1 | `GET /api/v1/auth/config` | `mode` is `Oidc`, and `authority`, `clientId` and `scopes` match the settings |
| 2 | Open the web application and choose **Sign in** | Browser is sent to the provider; after sign-in it returns to `/auth/callback` and then to the dashboard |
| 3 | First sign-in of the test user | API log shows `Provisioned SSO user <name> (<id>) without roles`; screens show "no permission" |
| 4 | Administrator assigns role `AUD` to the new `SSO` user (Users screen) | After at most 15 seconds (user cache) the user sees Reports and the Audit log, nothing else |
| 5 | `GET /api/v1/auth/me` with the browser's token | `username` equals the provider's user name claim; `roles` is `["AUD"]` |
| 6 | Call the API with a token for another audience (for example a Graph token) | 401 |
| 7 | Sign out | Provider session ends (RP-initiated logout); the web application returns to `/sign-in` |
| 8 | Remove role `AUD` | Within 15 seconds API calls return 403 |
| 9 | Record the token's `iss`, `aud`, user-name and subject claims (from the browser developer tools; do not store the token) | Values match the table above; note any difference in this guide |

Record results in `docs/project/evidence/` with the date, provider version and tenant or farm name (no secrets,
no tokens).

## Not in scope

- Group or role claims from the provider. Roles stay administered in MDMS (decision 23, Q-04 and Q-16).
- SAML and WS-Federation. MDMS supports OIDC only.
