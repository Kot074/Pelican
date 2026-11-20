import { Component, OnInit, HostListener, inject, computed, ChangeDetectorRef } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { LoginService } from '../../services/login.service';
import { HealthCheckService } from '../../services/health-check.service';
import { ShortnamePipe } from '../../pipes/shortname.pipe';
import { PelicanLogo } from '../common/pelican-logo/pelican-logo';

@Component({
  imports: [
    RouterLinkActive,
    RouterLink,
    RouterOutlet,
    ShortnamePipe,
    PelicanLogo,
  ],
  selector: 'app-main',
  styleUrl: './main.css',
  templateUrl: './main.html',
})
export class Main implements OnInit {
  protected isAdmin = computed(() => {
    const user = this.currentUser();
    return user?.role === 'Admin';
  });
  protected currentUser = inject(LoginService).whoAmI();
  protected isMenuOpen = false;
  protected isAdministrationOpen = false;
  protected usersServiceAvailable = false;

  private healthCheckService = inject(HealthCheckService);
  private loginService = inject(LoginService);
  private cdr = inject(ChangeDetectorRef);

  constructor(private router: Router) {}

  ngOnInit(): void {
    // Проверяем доступность Users API при загрузке
    this.checkUsersService();
  }

  protected checkUsersService(): void {
    this.healthCheckService.checkService().subscribe({
      next: () => {
        this.usersServiceAvailable = this.healthCheckService.isServiceAvailable();
        this.cdr.markForCheck();
      }
    });
  }

  protected logout(): void {
    this.loginService.logout();
    this.router.navigate(['/login']);
  }

  protected toggleMenu(): void {
    if (this.isMenuOpen) {
      this.closeMenu();
      return;
    }
    this.isMenuOpen = true;
  }

  protected closeMenu(): void {
    this.isMenuOpen = false;
    this.isAdministrationOpen = false;
  }

  protected closeAdministrationOnEscape(event: Event, toggle: HTMLButtonElement): void {
    if (!this.isAdministrationOpen) return;
    event.preventDefault();
    this.isAdministrationOpen = false;
    toggle.focus();
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: MouseEvent): void {
    const target = event.target as HTMLElement;
    if (!target.closest('.menu') && !target.closest('.burger-btn')) {
      this.closeMenu();
    } else if (!target.closest('.menu__administration')) {
      this.isAdministrationOpen = false;
    }
  }
}
