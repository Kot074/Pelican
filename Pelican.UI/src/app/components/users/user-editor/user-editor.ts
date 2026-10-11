import { Component, input, output, signal, inject, computed, effect, QueryList, ViewChildren, ElementRef } from '@angular/core';
import { UserDto, UserRole } from '../../../models/UserDto';
import { UsersService, UserError } from '../../../services/users.service';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { CommonModule } from '@angular/common';
import { ToastService } from '../../../services/toast.service';
import { ConfirmService } from '../../../services/confirm.service';
import { LoginService } from '../../../services/login.service';
import { PhoneMaskDirective } from '../../../directives/phone-mask.directive';

@Component({
  imports: [ReactiveFormsModule, CommonModule, PhoneMaskDirective],
  selector: 'app-user-editor',
  styleUrl: './user-editor.css',
  templateUrl: './user-editor.html',
})
export class UserEditor {
  public user = signal<UserDto | undefined>(undefined);
  protected userForm = new FormGroup({
    lastName: new FormControl('', { validators: [Validators.required] }),
    name: new FormControl('', { validators: [Validators.required] }),
    patronymic: new FormControl(''),
    birthday: new FormControl('', { validators: [Validators.required] }),
    phone: new FormControl('', { validators: [Validators.required] }),
    email: new FormControl('', { validators: [Validators.required] }),
    role: new FormControl('User', { validators: [Validators.required] }),
    password: new FormControl('')
  });

  public userId = input<string | null>(null);
  protected close = output<void>();
  protected saving = signal(false);
  protected showPassword = false;

  /**
   * Создаётся ли новый пользователь
   */
  protected isCreating = computed(() => {
    return this.userId() === null;
  });

  @ViewChildren('passwordInput') passwordInputs!: QueryList<ElementRef<HTMLInputElement>>;

  private usersService = inject(UsersService);
  private toastService = inject(ToastService);
  private confirmService = inject(ConfirmService);
  private loginService = inject(LoginService);

  /**
   * Редактирует ли пользователь свою собственную карточку
   */
  protected isOwnUser = computed(() => {
    const editingUserId = this.userId();
    const currentUser = this.loginService.whoAmI()();
    return editingUserId !== null && currentUser?.userId === editingUserId;
  });

  /**
   * Заблокировано ли поле роли
   */
  protected isRoleReadOnly = computed(() => {
    return this.isOwnUser();
  });

  /**
   * Можно ли удалить этого пользователя
   * (нельзя удалить себя)
   */
  protected canDeleteUser = computed(() => {
    return !this.isOwnUser();
  });

  constructor() {
    // Блокируем поле роли при редактировании своей карточки
    effect(() => {
      const readOnly = this.isRoleReadOnly();
      const roleControl = this.userForm.get('role');
      if (roleControl) {
        if (readOnly && !roleControl.disabled) {
          roleControl.disable();
        } else if (!readOnly && roleControl.disabled) {
          roleControl.enable();
        }
      }
    });

    // Делаем пароль обязательным при создании пользователя
    effect(() => {
      const passwordControl = this.userForm.get('password');
      if (passwordControl) {
        if (this.isCreating()) {
          passwordControl.setValidators([Validators.required]);
        } else {
          passwordControl.clearValidators();
        }
        passwordControl.updateValueAndValidity();
      }
    });
  }

  /**
   * Переключает видимость пароля
   */
  protected togglePasswordVisibility(): void {
    this.showPassword = !this.showPassword;
    this.passwordInputs.forEach(input => {
      input.nativeElement.type = this.showPassword ? 'text' : 'password';
    });
  }



  public closeEditor(): void {
    this.close.emit();
  }

  public save(): void {
    if (this.userForm.invalid) {
      this.userForm.markAllAsTouched();
      this.saving.set(false);
      return;
    }

    this.saving.set(true);

    const formValue = this.userForm.getRawValue();
    const currentUserId = this.user()?.id;

    // Нормализуем телефон
    const phoneInput = formValue.phone || '';
    const rawPhone = phoneInput.replace(/\D/g, '');
    const cleanPhone = rawPhone.length > 10
      ? rawPhone.substring(rawPhone.length - 10)
      : rawPhone;

    // Формируем данные пользователя
    const userData: Partial<UserDto> & Record<string, unknown> = {
      name: formValue.name || '',
      lastName: formValue.lastName || '',
      patronymic: formValue.patronymic || '',
      email: formValue.email || '',
      phone: cleanPhone,
      role: formValue.role as UserRole
    };

    // Отправляем дату в формате ISO
    if (formValue.birthday) {
      (userData as Record<string, unknown>)['birthday'] = new Date(formValue.birthday).toISOString().split('T')[0];
    }

    // Пароль отправляем только если он заполнен
    if (formValue.password) {
      userData.password = formValue.password;
    }

    const observable = currentUserId
      ? this.usersService.save(currentUserId, userData)
      : this.usersService.create(userData);

    observable.subscribe({
      next: () => {
        this.saving.set(false);
        this.toastService.success(currentUserId ? 'Пользователь сохранен' : 'Пользователь создан');
        this.close.emit();
      },
      error: (error: UserError) => {
        this.saving.set(false);
        this.toastService.error(error.message);

        if (error.field === 'phone') {
          this.userForm.get('phone')?.setErrors({ invalid: true });
        } else if (error.field === 'email') {
          this.userForm.get('email')?.setErrors({ invalid: true });
        }
      }
    });
  }

  public delete(): void {
    const userId = this.userId();
    if (!userId) return;

    // Проверка: нельзя удалить себя
    if (this.isOwnUser()) {
      return;
    }

    this.saving.set(true);

    this.confirmService.open('Вы уверены, что хотите удалить пользователя?', {
      title: 'Удаление пользователя',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.usersService.delete(userId).subscribe({
          next: () => {
            this.saving.set(false);
            this.toastService.success('Пользователь удален');
            this.close.emit();
          },
          error: () => {
            this.saving.set(false);
            this.toastService.error('Ошибка при удалении пользователя');
          }
        });
      } else {
        this.saving.set(false);
      }
    });
  }

  /**
   * Форматирует телефон по маске +7 (___) ___-__-__
   */
  private formatPhoneForMask(phone: string): string {
    const digits = phone.replace(/\D/g, '');
    const cleanDigits = digits.length > 0 && digits[0] === '7' ? digits.substring(1) : digits;
    return '+7 (' +
      cleanDigits.substring(0, 3) + ') ' +
      (cleanDigits.length > 3 ? cleanDigits.substring(3, 6) : '') +
      (cleanDigits.length > 6 ? '-' + cleanDigits.substring(6, 8) : '') +
      (cleanDigits.length > 8 ? '-' + cleanDigits.substring(8, 10) : '');
  }

  ngOnInit(): void {
    const userId = this.userId();
    if (userId) {
      const userData = this.usersService.getOne(userId);
      this.user.set(userData);
      if (userData) {
        let phone = userData.phone;
        if (phone) {
          // Нормализуем телефон к формату +7XXXXXXXXXX
          if (phone.startsWith('8')) {
            phone = '+7' + phone.substring(1);
          } else if (!phone.startsWith('+7')) {
            phone = '+7' + phone;
          }
          // Форматируем для отображения в маске
          phone = this.formatPhoneForMask(phone);
        }
        this.userForm.patchValue({
          name: userData.name,
          lastName: userData.lastName,
          patronymic: userData.patronymic,
          email: userData.email,
          phone: phone,
          role: userData.role,
          birthday: userData.birthday instanceof Date
            ? userData.birthday.toISOString().split('T')[0]
            : new Date(userData.birthday).toISOString().split('T')[0]
        });
      }
    } else {
      this.user.set(undefined);
      this.userForm.reset({ role: 'User' });
    }
  }
}
