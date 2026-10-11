import {IMan} from '../interfaces/IMan';
import {AuthResponse} from './AuthResponse';

export class CurrentUserDto implements IMan {
  constructor(
    public lastName: string,
    public name: string,
    public patronymic: string,
    public role: string,
    public userId?: string,
    public phone?: string
  ) {}

  /**
   * Преобразование AuthResponse в CurrentUserDto
   */
  static fromAuthResponse(response: AuthResponse): CurrentUserDto {
    return new CurrentUserDto(
      response.lastName,
      response.name,
      response.patronic || '',
      response.role,
      response.userId,
      response.phone
    );
  }

  /**
   * Полное имя пользователя
   */
  get fullName(): string {
    return [this.lastName, this.name, this.patronymic].filter(Boolean).join(' ');
  }
}
