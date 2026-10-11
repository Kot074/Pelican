import {IMan} from '../interfaces/IMan';

export type UserRole = 'User' | 'Admin';

export class UserDto implements IMan{
  constructor(
    public id: string,
    public name: string,
    public lastName: string,
    public patronymic: string,
    public email: string,
    public phone: string,
    public birthday: Date,
    public password: string,
    public role: UserRole
  ) {}
}
