import {HttpErrorResponse} from '@angular/common/http';

export function emailAttemptKey(url: string, payload: object): string {
  const storageKey = emailAttemptStorageKey(url, payload);
  const existing = sessionStorage.getItem(storageKey);
  if (existing) return existing;

  const bytes = crypto.getRandomValues(new Uint8Array(16));
  const key = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('');
  sessionStorage.setItem(storageKey, key);
  return key;
}

export function forgetEmailAttempt(url: string, payload: object): void {
  sessionStorage.removeItem(emailAttemptStorageKey(url, payload));
}

export function emailAttemptError(error: unknown): string | undefined {
  if (!(error instanceof HttpErrorResponse)) return undefined;
  if (error.status === 0 || error.status >= 500) {
    return 'Результат отправки не подтверждён. Повторите проверку после восстановления связи.';
  }
  return typeof error.error?.message === 'string' ? error.error.message : undefined;
}

export function hasDefinitiveEmailError(error: unknown): boolean {
  return error instanceof HttpErrorResponse &&
    ([400, 403, 404, 422].includes(error.status) ||
      (error.status === 409 && !error.error?.deliveryUnconfirmed));
}

function emailAttemptStorageKey(url: string, payload: object): string {
  return 'pelican.email-attempt:' + url + ':' + JSON.stringify(payload);
}
