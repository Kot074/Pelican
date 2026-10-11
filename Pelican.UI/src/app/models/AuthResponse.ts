/**
 * Ответ от POST /api/Login и GET /api/Login/me
 */
export class AuthResponse {
  constructor(
    public token: string,
    public userId: string,
    public phone: string,
    public role: string,
    public name: string,
    public lastName: string,
    public patronic: string | null,
    public refreshToken?: string
  ) {}
}
