import { inject } from '@angular/core';
import { Router, ActivatedRouteSnapshot, RouterStateSnapshot } from '@angular/router';
import { LoginService } from '../../services/login.service';

export const mainGuard = async (
  _route: ActivatedRouteSnapshot,
  _state: RouterStateSnapshot
) => {
  const loginService = inject(LoginService);
  const router = inject(Router);

  // Сессия уже восстановлена APP_INITIALIZER
  const currentUser = loginService.whoAmI();

  if (currentUser()) {
    return true;
  }

  // Если сессии нет, пробуем восстановить и обновить токен
  try {
    await loginService.ensureAuthenticated();
  } catch {
    // Если восстановление не удалось, редирект на логин
  }

  if (currentUser()) {
    return true;
  }

  router.navigate(['login']);
  return false;
};

export const templatesAdminGuard = () => {
  const currentUser = inject(LoginService).whoAmI();
  return currentUser()?.role === 'Admin' || inject(Router).createUrlTree(['/banners']);
};
