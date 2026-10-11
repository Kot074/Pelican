import { Injectable, signal, WritableSignal, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { UserDto } from '../models/UserDto';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { Observable, throwError } from 'rxjs';
import { catchError, map } from 'rxjs/operators';
import { ToastService } from './toast.service';

export interface UserError {
  message: string;
  field?: string;
}

@Injectable({ providedIn: 'root' })
export class UsersService {
  private users = signal<UserDto[]>([]);
  private baseUrl = `${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`;
  private toastService = inject(ToastService);

  constructor(private http: HttpClient) {}

  getAll(): WritableSignal<UserDto[]> {
    return this.users;
  }

  loadUsers(): Observable<void> {
    return this.http.get<UserDto[]>(this.baseUrl).pipe(
      map(data => {
        this.users.set(data);
        return undefined;
      }),
      catchError(error => {
        console.error('Failed to load users:', error);
        this.toastService.error('Не удалось загрузить список пользователей');
        return throwError(() => error);
      })
    );
  }

  getOne(id: string): UserDto | undefined {
    return this.users().find(user => user.id === id);
  }

  create(user: Partial<UserDto>): Observable<UserDto> {
    return this.http.post<UserDto>(this.baseUrl, user).pipe(
      map((createdUser) => {
        const currentUsers = this.users();
        this.users.set([...currentUsers, createdUser]);
        return createdUser;
      }),
      catchError(error => {
        const userError: UserError = {
          message: 'Ошибка при создании пользователя',
          field: 'general'
        };

        if (error.error?.errors) {
          const errors = error.error.errors;
          if (errors.phone && errors.phone.length > 0) {
            userError.message = errors.phone[0];
            userError.field = 'phone';
          } else if (errors.email && errors.email.length > 0) {
            userError.message = errors.email[0];
            userError.field = 'email';
          }
        }

        return throwError(() => userError);
      })
    );
  }

  save(id: string, user: Partial<UserDto>): Observable<UserDto> {
    return this.http.put<UserDto>(`${this.baseUrl}/${id}`, user).pipe(
      map((updatedUser) => {
        const currentUsers = this.users();
        const updatedUsers = currentUsers.map(u =>
          u.id === id ? updatedUser : u
        );
        this.users.set(updatedUsers);
        return updatedUser;
      }),
      catchError(error => {
        const userError: UserError = {
          message: 'Ошибка при обновлении пользователя',
          field: 'general'
        };

        if (error.error?.errors) {
          const errors = error.error.errors;
          if (errors.phone && errors.phone.length > 0) {
            userError.message = errors.phone[0];
            userError.field = 'phone';
          } else if (errors.email && errors.email.length > 0) {
            userError.message = errors.email[0];
            userError.field = 'email';
          }
        }

        return throwError(() => userError);
      })
    );
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(
      map(() => {
        const currentUsers = this.users();
        this.users.set(currentUsers.filter(u => u.id !== id));
      }),
      catchError(error => {
        console.error('Failed to delete user:', error);
        this.toastService.error('Не удалось удалить пользователя');
        return throwError(() => error);
      })
    );
  }

  refresh(): void {
    this.loadUsers().subscribe();
  }
}
