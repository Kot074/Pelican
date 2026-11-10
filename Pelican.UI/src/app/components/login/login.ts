import { Component, inject } from '@angular/core';
import {
  FormBuilder,
  FormGroup,
  ReactiveFormsModule,
  Validators
} from '@angular/forms';
import { Router } from '@angular/router';
import { PhoneMaskDirective } from '../../directives/phone-mask.directive';
import { LoginService, AuthError } from '../../services/login.service';
import { LoginDto } from '../../models/LoginDto';
import { ToastService } from '../../services/toast.service';
import { PelicanLogo } from '../common/pelican-logo/pelican-logo';

@Component({
  imports: [ReactiveFormsModule, PhoneMaskDirective, PelicanLogo],
  selector: 'app-login',
  styleUrl: './login.css',
  templateUrl: './login.html',
})
export class Login {
  protected authForm: FormGroup;
  protected loading = false;
  protected showPassword = false;

  private fb = inject(FormBuilder);
  private loginService = inject(LoginService);
  private toastService = inject(ToastService);
  private router = inject(Router);

  constructor() {
    this.authForm = this.fb.group({
      phone: ['', [Validators.required]],
      password: ['', Validators.required],
      rememberMe: [false]
    });
  }

  /**
   * Переключает видимость пароля
   */
  protected togglePasswordVisibility(): void {
    this.showPassword = !this.showPassword;
  }

  protected onSubmit(): void {
    if (this.authForm.invalid) {
      return;
    }

    this.loading = true;

    const loginDto = this.authForm.value as LoginDto;

    this.loginService.login(loginDto).subscribe({
      next: () => {
        this.loading = false;
        this.router.navigate(['/']);
      },
      error: (error: AuthError) => {
        this.loading = false;
        this.toastService.error(error.message);
      }
    });
  }
}
