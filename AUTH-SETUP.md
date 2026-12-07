# Golf Parser — private login

Public registration is intentionally disabled. Every user must be created by an administrator or inserted by an administrator through the protected API.

## Security model

- `POST /api/auth/login` is the only anonymous application API endpoint.
- All `/api/tournaments` endpoints require a valid JWT.
- Passwords are stored as ASP.NET Core `PasswordHasher` hashes; plaintext passwords are never stored.
- Roles: `Admin` and `User`.
- Only `Admin` can list/create/deactivate users.
- JWT lifetime: 8 hours.
- The signing key and initial admin credentials are stored in .NET User Secrets, not in appsettings or source control.
- Existing tournament/player data is preserved. Startup creates the `dbo.Users` table idempotently if it does not exist.

## First-time setup (Windows / Visual Studio)

1. Open PowerShell in `backend/GolfParser.Api`.
2. Run:

   ```powershell
   .\setup-auth.ps1
   ```

3. Enter an initial administrator username and password (at least 12 characters).
4. Start the API. On first startup it creates the `Users` table and inserts the initial Admin account if it does not already exist.
5. Start the frontend and sign in with that administrator account.

The setup script generates a random 64-byte JWT signing key and stores all secrets using `dotnet user-secrets`.

If you prefer manual setup, run `dotnet user-secrets init`, then set:
- `Auth:Jwt:SigningKey` — random secret, at least 32 bytes.
- `Auth:BootstrapAdmin:Username`
- `Auth:BootstrapAdmin:Password` — at least 12 characters.

## Creating additional users

Sign in as Admin, open Swagger (`/swagger`), click **Authorize**, then use the JWT returned by `/api/auth/login` (paste the token without the `Bearer ` prefix).

Call `POST /api/auth/users` with:

```json
{
  "username": "analyst1",
  "password": "A-long-unique-password",
  "role": "User"
}
```

To create another administrator, use `"role": "Admin"`. There is no public registration page or endpoint.

List accounts with `GET /api/auth/users`. Disable an account with `PATCH /api/auth/users/{id}/active`:

```json
{ "isActive": false }
```

A disabled user cannot log in. Existing JWTs remain valid until they expire (maximum 8 hours); restart/revoke signing key if immediate global invalidation is required.

## Notes

- Use HTTPS outside local development.
- Keep User Secrets and database backups private.
- Do not commit credentials, JWT signing keys, or user password lists.
- The frontend keeps the short-lived access token in browser local storage for refresh persistence. For a public internet deployment, consider an HttpOnly Secure cookie or a backend-for-frontend design to reduce token exposure to browser scripts.
