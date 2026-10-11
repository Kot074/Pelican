export class LoginDto {
  constructor(
    public phone: string,
    public password: string,
    public rememberMe: boolean
  ) {}
}
