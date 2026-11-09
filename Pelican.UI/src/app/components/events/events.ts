import { Component, inject, signal, computed, OnInit } from '@angular/core';
import { EventsService } from '../../services/events.service';
import { CommonModule } from '@angular/common';
import { EventModel } from '../../models/EventModel';
import { FormsModule } from '@angular/forms';
import { EventEditor } from './event-editor/event-editor';
import { ToastService } from '../../services/toast.service';

@Component({
  imports: [CommonModule, FormsModule, EventEditor],
  selector: 'app-events',
  styleUrl: './events.css',
  templateUrl: './events.html',
})
export class Events implements OnInit {
  private eventsService = inject(EventsService);
  private toastService = inject(ToastService);

  protected events = signal<EventModel[]>([]);
  protected selectedEventId: number | null = null;
  protected isEditorOpen = false;
  protected searchQuery = signal('');
  protected searchOpen = signal(false);
  protected isChecking = signal(true);

  protected filteredEvents = computed(() => {
    const query = this.searchQuery().toLowerCase().trim();
    if (!query) return this.events();
    return this.events().filter(event =>
      event.categoryTitle.toLowerCase().includes(query) ||
      event.sectionTitle.toLowerCase().includes(query)
    );
  });

  ngOnInit(): void {
    this.events = this.eventsService.getAll();

    this.eventsService.loadEvents().subscribe({
      next: () => this.isChecking.set(false),
      error: () => this.isChecking.set(false)
    });
  }

  protected getCategoryUrl(categoryId: number): string {
    return `/component/content/category/${categoryId}`;
  }

  protected createEvent(): void {
    this.selectedEventId = null;
    this.isEditorOpen = true;
  }

  protected selectEvent(event: EventModel): void {
    this.selectedEventId = event.categoryId;
    this.isEditorOpen = true;
  }

  protected closeEditor(): void {
    this.isEditorOpen = false;
    this.selectedEventId = null;
  }

  protected copyToClipboard(text: string, event?: Event): void {
    if (event) {
      event.stopPropagation();
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(() => {
        this.toastService.info('URL скопирован');
      }).catch((err) => {
        this.toastService.error('Не удалось скопировать URL');
        console.error(err);
      });
    } else {
      const textArea = document.createElement('textarea');
      textArea.value = text;
      textArea.style.position = 'fixed';
      textArea.style.left = '-999999px';
      document.body.appendChild(textArea);
      textArea.select();
      try {
        document.execCommand('copy');
        this.toastService.info('URL скопирован');
      } catch (err) {
        this.toastService.error('Не удалось скопировать URL');
        console.error(err);
      }
      document.body.removeChild(textArea);
    }
  }
}
