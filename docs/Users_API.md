# Pelican.Users Service - API Documentation

## Overview

### Initial administrator bootstrap

At startup, Pelican.Users checks the active user store for an `Admin`. If none exists, including when ordinary users already exist, startup creates one administrator using operator-provided configuration values `InitialAdmin__Name`, `InitialAdmin__LastName`, `InitialAdmin__Email`, `InitialAdmin__Phone`, and `InitialAdmin__Password`. The password is required only when no Admin exists, is hashed using the existing Users password hasher, and has no built-in default. Supply it through the deployment secret manager; do not commit it to configuration files or logs. If an Admin already exists, startup leaves all accounts unchanged and does not require these initial credentials. If the required configuration is missing/invalid or the bootstrap write fails, Users startup fails rather than serving without an administrator.

**Base URL:** `http://localhost:7400`  
**Version:** 0.0.3  
**Specification:** OpenAPI 3.1.1

User management service with JWT authentication, PostgreSQL storage, and role-based access control.

---

## Table of Contents

- [Authentication](#authentication)
- [Users API](#users-api)
- [Login API](#login-api)
- [Info API](#info-api)
- [Data Models](#data-models)
- [Error Handling](#error-handling)

---

## Authentication

The service uses JWT (JSON Web Tokens) with HS256 algorithm for authentication and refresh tokens for seamless session management. Refresh requests are sent to `POST /api/Login/refresh`; the UI refreshes proactively near expiry and retries an authorized request once after a `401` when refresh succeeds.

### Token Lifetime

| Token Type | Lifetime | Storage |
|------------|----------|---------|
| Access Token | 15 minutes | In-memory (JWT) |
| Refresh Token | 7 days | PostgreSQL database |

### Getting Tokens

Authenticate by sending credentials to the login endpoint. On success, receive both access and refresh tokens.

### Using the Token

Include the access token in the `Authorization` header:

```
Authorization: Bearer <access_token_here>
```

### Token Refresh

When the access token expires (15 minutes), use the refresh token to get a new pair without re-authentication.

```http
POST /api/Login/refresh
Content-Type: application/json
```

**Request Body:**

```json
{
  "token": "<expired_access_token>",
  "refreshToken": "<valid_refresh_token>"
}
```

The access token may be expired; the endpoint still validates its signature, issuer, audience, algorithm, and not-before time. It does not use the expired access token as a Bearer credential to look up a user. The supplied refresh token must remain active and unexpired and must belong to the same user and role; the user returned by the atomic Proxy rotation must match the access-token subject. A successful request atomically rotates the refresh token, so the returned refresh token replaces the submitted one. If refresh fails, the UI does not retry the original request with the old access token and clears the local session.

**Response 200 OK:**

```json
{
  "token": "<new_access_token>",
  "refreshToken": "<new_refresh_token>",
  "expiresAt": "2024-01-01T10:15:00.000Z"
}
```

**Response 401 Unauthorized:**

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.2",
  "title": "One or more validation errors occurred.",
  "status": 401,
  "errors": {
    "": ["Invalid or expired token"]
  }
}
```

**Important:** If the user's role has changed in the database, the refresh will be rejected with message "Role changed, please login again". The user must re-authenticate to get tokens with the new role.

---

## Users API

**Route:** `/api/Users`  
**Access:** Admin only

### Get All Users

Retrieve a list of all users.

```http
GET /api/Users
Authorization: Bearer <token>
```

**Response 200 OK:**

```json
[
  {
    "id": "550e8400-e29b-41d4-a716-446655440000",
    "name": "John",
    "lastName": "Doe",
    "patronymic": "Smith",
    "email": "john@example.com",
    "phone": "9991234567",
    "birthday": "1990-01-15",
    "role": "User",
    "createdAt": "2024-01-01T10:00:00.000Z",
    "updatedAt": null
  }
]
```

### Get User by ID

Retrieve a single user by their unique identifier.

```http
GET /api/Users/{id}
Authorization: Bearer <token>
```

**Path Parameters:**

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| id | UUID | Yes | User unique identifier |

**Response 200 OK:**

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "name": "John",
  "lastName": "Doe",
  "patronymic": "Smith",
  "email": "john@example.com",
  "phone": "9991234567",
  "birthday": "1990-01-15",
  "role": "User",
  "createdAt": "2024-01-01T10:00:00.000Z",
  "updatedAt": null
}
```

### Create User

Create a new user account.

```http
POST /api/Users
Authorization: Bearer <token>
Content-Type: application/json
```

**Request Body:**

```json
{
  "name": "John",
  "lastName": "Doe",
  "patronymic": "Smith",
  "email": "john@example.com",
  "phone": "+7 (999) 123-45-67",
  "password": "SecurePass123!",
  "role": "User",
  "birthday": "1990-01-15"
}
```

**Field Descriptions:**

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| name | string | Yes | User first name |
| lastName | string | Yes | User last name |
| patronymic | string | No | User middle name |
| email | string | Yes | Unique email address |
| phone | string | Yes | Phone number (auto-normalized to 10 digits) |
| password | string | Yes | Password (hashed with SHA256) |
| role | string | No | Role: "User" or "Admin" (default: "User") |
| birthday | date | No | Date of birth (ISO 8601 format) |

**Phone Normalization:**

The service automatically normalizes phone numbers:
- Removes `+7`, `8` at start
- Removes `()`, `-`, spaces
- Result: 10 digits

**Examples:**
- `+7 (999) 123-45-67` → `9991234567`
- `89991234567` → `9991234567`
- `9991234567` → `9991234567`

**Response 200 OK:**

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "name": "John",
  "lastName": "Doe",
  "patronymic": "Smith",
  "email": "john@example.com",
  "phone": "9991234567",
  "birthday": "1990-01-15",
  "role": "User",
  "createdAt": "2024-01-01T10:00:00.000Z",
  "updatedAt": null
}
```

**Response 400 Bad Request:**

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Phone": ["Phone '9991234567' is already taken."]
  }
}
```

### Update User

Update an existing user (partial update supported).

**Security Restrictions:**
- Users cannot change their own role
- Only Admin users can access this endpoint

```http
PUT /api/Users/{id}
Authorization: Bearer <token>
Content-Type: application/json
```

**Request Body:**

```json
{
  "name": "Jane",
  "email": "jane@example.com"
}
```

Only provided fields will be updated. All fields are optional except `id` (from path).

**Response 200 OK:**

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "name": "Jane",
  "lastName": "Doe",
  "patronymic": "Smith",
  "email": "jane@example.com",
  "phone": "9991234567",
  "birthday": "1990-01-15",
  "role": "User",
  "createdAt": "2024-01-01T10:00:00.000Z",
  "updatedAt": "2024-01-02T15:30:00.000Z"
}
```

**Response 400 Bad Request (Role Change Attempt):**

```json
{
  "status": 400,
  "errors": {
    "": ["Пользователь не может изменить свою собственную роль"]
  }
}
```

### Delete User

Delete a user by ID.

**Security Restrictions:**
- Users cannot delete themselves
- The last administrator cannot be deleted

```http
DELETE /api/Users/{id}
Authorization: Bearer <token>
```

**Response 200 OK:**

```
Empty body
```

**Response 400 Bad Request (Self-Delete Attempt):**

```json
{
  "status": 400,
  "errors": {
    "": ["Пользователь не может удалить сам себя"]
  }
}
```

**Response 400 Bad Request (Last Admin Delete Attempt):**

```json
{
  "status": 400,
  "errors": {
    "": ["Нельзя удалить единственного администратора в системе"]
  }
}
```

---

## Login API

**Route:** `/api/Login`  
**Access:** Public (no authentication required)

### Login

Authenticate with phone and password. Returns access token (15 min) and refresh token (7 days).

```http
POST /api/Login
Content-Type: application/json
```

**Request Body:**

```json
{
  "phone": "+7 (999) 123-45-67",
  "password": "Admin@123",
  "rememberMe": false
}
```

**Field Descriptions:**

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| phone | string | Yes | Phone number (will be normalized) |
| password | string | Yes | Password |
| rememberMe | boolean | No | Reserved for future use (default: false) |

**Response 200 OK:**

```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "refreshToken": "Y2Y3ZjM2YzAtMjRkZS00ZGNiLWI0NzYtOGU5ZjY3NzQ2YjY2",
  "expiresAt": "2024-01-01T10:15:00.000Z",
  "userId": "550e8400-e29b-41d4-a716-446655440000",
  "phone": "9991234567",
  "role": "Admin",
  "name": "System",
  "lastName": "Admin",
  "patronymic": null
}
```

**Response 401 Unauthorized:**

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.2",
  "title": "One or more validation errors occurred.",
  "status": 401,
  "errors": {
    "": ["Invalid phone or password."]
  }
}
```

### Get Current User

Retrieve information about the currently authenticated user. Always fetches fresh data from database.

```http
GET /api/Login/me
Authorization: Bearer <token>
```

**Response 200 OK:**

```json
{
  "userId": "550e8400-e29b-41d4-a716-446655440000",
  "phone": "9991234567",
  "role": "Admin",
  "name": "System",
  "lastName": "Admin",
  "patronymic": null
}
```

---

## Info API

**Route:** `/api/Info`  
**Access:** Public (no authentication required)

### Get Service Info

Retrieve service metadata and version information.

```http
GET /api/Info
```

**Response 200 OK:**

```json
{
  "name": "Pelican Users Service",
  "version": "0.0.1",
  "description": "User Management Service for the Pelican ecosystem",
  "timestamp": "2024-01-01T10:00:00.000Z"
}
```

### Get Log File

Retrieve application log file for a specific date.

```http
GET /api/Info/logs/{date}
```

**Path Parameters:**

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| date | datetime | Yes | Log file date (ISO 8601 format) |

**Response 200 OK:**

```
[log file content as plain text]
```

**Log Format:**

```
2024-01-01 10:00:00.000 +00:00 [INF] Actor=550e8400-e29b-41d4-a716-446655440000 Action=CREATED Target=660e8400-e29b-41d4-a716-446655440000 Details=Created user John Doe
```

---

## Data Models

### UserDto

Represents a user in the system.

```json
{
  "id": "uuid",
  "name": "string",
  "lastName": "string",
  "patronymic": "string",
  "email": "string",
  "phone": "string",
  "birthday": "date | null",
  "role": "string",
  "createdAt": "datetime",
  "updatedAt": "datetime | null"
}
```

### LoginRequest

Login credentials.

```json
{
  "phone": "string",
  "password": "string",
  "rememberMe": "boolean"
}
```

### LoginResponse

Authentication response with JWT access token, refresh token, and expiration time.

```json
{
  "token": "string (JWT access token, valid 15 min)",
  "refreshToken": "string (stored in DB, valid 7 days)",
  "expiresAt": "datetime",
  "userId": "uuid",
  "phone": "string",
  "role": "string",
  "name": "string",
  "lastName": "string",
  "patronymic": "string"
}
```

### RefreshRequest

Request to refresh expired access token.

```json
{
  "token": "string (expired access token)",
  "refreshToken": "string (valid refresh token)"
}
```

### RefreshResponse

New token pair after refresh.

```json
{
  "token": "string (new JWT access token)",
  "refreshToken": "string (new refresh token)",
  "expiresAt": "datetime"
}
```

### CreateUserRequest

Request body for creating a new user.

```json
{
  "name": "string (required)",
  "lastName": "string (required)",
  "patronymic": "string",
  "email": "string (required)",
  "phone": "string (required)",
  "password": "string (required)",
  "role": "string",
  "birthday": "date"
}
```

### UpdateUserRequest

Request body for updating an existing user (all fields optional).

```json
{
  "name": "string",
  "lastName": "string",
  "patronymic": "string",
  "email": "string",
  "phone": "string",
  "password": "string",
  "role": "string",
  "birthday": "date"
}
```

---

## Error Handling

### Standard HTTP Status Codes

| Code | Description |
|------|-------------|
| 200 | Success |
| 400 | Bad Request (validation errors, security restrictions) |
| 401 | Unauthorized (invalid/missing token, role changed) |
| 403 | Forbidden (insufficient permissions) |
| 404 | Not Found |
| 500 | Internal Server Error |

### Error Response Format

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.X.X",
  "title": "Error title",
  "status": 400,
  "errors": {
    "FieldName": ["Error message"]
  }
}
```

### Common Validation Errors

**Duplicate Phone:**

```json
{
  "status": 400,
  "errors": {
    "Phone": ["Phone '9991234567' is already taken."]
  }
}
```

**Duplicate Email:**

```json
{
  "status": 400,
  "errors": {
    "Email": ["Email 'john@example.com' is already taken."]
  }
}
```

**Self-Delete Attempt:**

```json
{
  "status": 400,
  "errors": {
    "": ["Пользователь не может удалить сам себя"]
  }
}
```

**Last Admin Delete Attempt:**

```json
{
  "status": 400,
  "errors": {
    "": ["Нельзя удалить единственного администратора в системе"]
  }
}
```

**Role Change Attempt:**

```json
{
  "status": 400,
  "errors": {
    "": ["Пользователь не может изменить свою собственную роль"]
  }
}
```

**Role Changed (Refresh Token Rejected):**

```json
{
  "status": 401,
  "title": "Unauthorized",
  "errors": {
    "": ["Role changed, please login again"]
  }
}
```

**Invalid Refresh Token:**

```json
{
  "status": 401,
  "title": "Unauthorized",
  "errors": {
    "": ["Invalid or expired token"]
  }
}
```

---

## Security Considerations

### Password Storage

Passwords are hashed using SHA256 (without salt). This is suitable for development but **not recommended for production**. For production, use bcrypt or Argon2.

### JWT Configuration

- **Algorithm:** HS256
- **Issuer:** Pelican.Users
- **Audience:** Pelican.Users.Client
- **Access Token Expiration:** 15 minutes
- **Refresh Token Expiration:** 7 days (stored in PostgreSQL)
- **Refresh Token Revocation:** Old refresh tokens are revoked on each refresh

### Security Restrictions

| Action | Restriction | Error Message |
|--------|-------------|---------------|
| Self-delete | Users cannot delete themselves | "Пользователь не может удалить сам себя" |
| Last admin delete | Cannot delete the only admin | "Нельзя удалить единственного администратора в системе" |
| Role change | Users cannot change their own role | "Пользователь не может изменить свою собственную роль" |
| Role change detection | Refresh token rejected if role changed | "Role changed, please login again" |

### Refresh Token Security

- Refresh tokens are stored in PostgreSQL database
- Each refresh revokes the old token and generates a new one
- If user's role changes in database, refresh is rejected
- Users must re-authenticate after role changes to get tokens with correct permissions

### Role-Based Access

- **User:** Can access their own data
- **Admin:** Full access to all user management endpoints

---

## Default Admin Account

After first run, the system creates a default admin user:

- **Phone:** `1234567890` (normalized)
- **Password:** `123456`
- **Role:** Admin
- **Name:** System Admin

**⚠️ Important:** Change these credentials immediately after first login!

---

## Logging

Application logs are stored as rolling daily files (30-day retention):

- **Location:** `logs/log-{date}.txt`
- **Format:** `{Timestamp} [{Level}] {Message}{Exception}`
- **Retention:** 30 days

### Audit Log Actions

| Action | Description |
|--------|-------------|
| CREATED | User created |
| UPDATED | User updated |
| DELETED | User deleted |
| ROLE_CHANGED | User role changed |
| LOGIN_SUCCESS | Successful authentication |
| LOGIN_FAILED | Failed authentication attempt |

---

## OpenAPI Specification

The OpenAPI 3.1.1 specification is available at:

```
http://localhost:7400/openapi/v1.json
```

Use this specification with:
- Postman (import JSON)
- Swagger UI (self-hosted)
- Any OpenAPI-compatible client

---

## Quick Start Examples

### 1. Login as Admin

```bash
curl -X POST http://localhost:7400/api/Login \
  -H "Content-Type: application/json" \
  -d '{
    "phone": "1234567890",
    "password": "123456"
  }'
```

**Response includes:**
- `token` — access token (15 min)
- `refreshToken` — refresh token (7 days)
- `expiresAt` — access token expiration time

### 2. Refresh Token

```bash
curl -X POST http://localhost:7400/api/Login/Refresh \
  -H "Content-Type: application/json" \
  -d '{
    "token": "<expired_access_token>",
    "refreshToken": "<valid_refresh_token>"
  }'
```

### 3. Create New User

```bash
curl -X POST http://localhost:7400/api/Users \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer YOUR_TOKEN" \
  -d '{
    "name": "John",
    "lastName": "Doe",
    "email": "john@example.com",
    "phone": "+7 (999) 111-22-33",
    "password": "SecurePass123!",
    "role": "User"
  }'
```

### 4. Get All Users

```bash
curl http://localhost:7400/api/Users \
  -H "Authorization: Bearer YOUR_TOKEN"
```

### 5. Get Current User

```bash
curl http://localhost:7400/api/Login/me \
  -H "Authorization: Bearer YOUR_TOKEN"
```

---

## Support

For issues or questions, refer to the OpenAPI specification or contact the development team.
