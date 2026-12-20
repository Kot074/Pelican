import {HttpClient} from '@angular/common/http';
import {Component, DestroyRef, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormsModule} from '@angular/forms';
import {ToastService} from '../../services/toast.service';
import {Consumer, ConsumerEditor} from '../common/consumer-editor/consumer-editor';
import {Subject, catchError, map, of, startWith, switchMap, timer} from 'rxjs';

@Component({
  selector: 'app-consumers',
  imports: [FormsModule, ConsumerEditor],
  templateUrl: './consumers.html',
  styleUrl: './consumers.scss',
})
export class Consumers {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly endpoint = '/consumersApi/consumers';
  private readonly searches = new Subject<{search: string; page: number; debounce: boolean}>();
  private readonly toast = inject(ToastService);

  protected readonly cards = signal<Consumer[]>([]);
  protected readonly loading = signal(true);
  protected readonly page = signal(1);
  protected readonly pageCount = signal(1);
  protected readonly listError = signal('');
  protected query = '';

  constructor() {
    this.searches.pipe(
      startWith({search: '', page: 1, debounce: false}),
      switchMap(({search, page, debounce}) => {
        this.loading.set(true);
        this.listError.set('');
        return (debounce ? timer(500) : of(0)).pipe(
          switchMap(() => this.http.get<{items: Consumer[]; page: number; pageCount: number}>(this.endpoint + "/page", {params: {search, page}})),
          map(result => ({...result, error: ''})),
          catchError(() => of({items: [], page, pageCount: this.pageCount(), error: 'Не удалось загрузить клиентов.'})),
        );
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(({items, page, pageCount, error}) => {
      this.cards.set(items);
      this.page.set(page);
      this.pageCount.set(pageCount);
      this.listError.set(error);
      this.loading.set(false);
    });
  }

  protected search(query: string): void {
    this.query = query;
    this.searches.next({search: query, page: 1, debounce: true});
  }

  protected loadPage(page: number): void {
    this.searches.next({search: this.query, page, debounce: false});
  }

  protected updateInputHint(input: HTMLInputElement): void {
    input.title = input.scrollWidth > input.clientWidth ? input.value : '';
  }

  protected clientRemoved(): void {
    this.loadPage(this.page());
    this.toast.success('Клиент удалён');
  }
}
