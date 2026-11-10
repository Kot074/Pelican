import { Component, signal, inject } from '@angular/core';
import { UsersService } from '../../services/users.service';
import { UserDto } from '../../models/UserDto';
import { DatePipe } from '@angular/common';
import { PhonePipe } from '../../pipes/phone.pipe';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { UserEditor } from './user-editor/user-editor';

@Component({
  imports: [
    DatePipe,
    PhonePipe,
    FormsModule,
    UserEditor
  ],
  selector: 'app-users',
  styleUrl: './users.css',
  templateUrl: './users.html',
})
export class Users {
  protected users = signal<UserDto[]>([]);
  protected selectedUser: UserDto | undefined;
  protected searchQuery = signal('');
  protected searchOpen = signal(false);
  protected isEditorOpen = false;
  protected isChecking = signal(true);

  private usersService = inject(UsersService);
  private router = inject(Router);

  constructor() {
    this.users = this.usersService.getAll();
    this.usersService.loadUsers().subscribe({
      next: () => this.isChecking.set(false),
      error: () => this.isChecking.set(false)
    });
  }

  protected get filteredUsers(): UserDto[] {
    const query = this.searchQuery().toLowerCase().trim();
    if (!query) return this.users();
    return this.users().filter(user =>
      user.lastName.toLowerCase().includes(query) ||
      user.name.toLowerCase().includes(query) ||
      user.patronymic.toLowerCase().includes(query) ||
      user.phone.includes(query) ||
      user.email.toLowerCase().includes(query)
    );
  }

  protected selectUser(user: UserDto) {
    this.selectedUser = user;
    this.isEditorOpen = true;
  }

  protected createUser(): void {
    this.selectedUser = undefined;
    this.isEditorOpen = true;
  }

  protected closeEditor(): void {
    this.isEditorOpen = false;
    this.selectedUser = undefined;
    this.usersService.refresh();
  }
}
