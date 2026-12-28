import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiResponseDto, RoomTypeDto } from '../../models/room-type.model';
import { Room, RoomService } from '../../services/room.service';
import { RoomTypeService } from '../../services/room-type.service';

@Component({
  selector: 'app-room-tariff',
  imports: [CommonModule, FormsModule],
  template: `
    <main class="tariff-page">
      <header class="page-header">
        <div>
          <p class="eyebrow">Rates &amp; availability</p>
          <h1>Room Tariff</h1>
          <p class="subtitle">Review room rates and availability for your selected dates.</p>
        </div>
      </header>

      <form class="search-panel" (ngSubmit)="loadAvailability()">
        <label>
          <span>From</span>
          <input type="date" name="checkIn" [(ngModel)]="checkIn" required />
        </label>
        <label>
          <span>To</span>
          <input type="date" name="checkOut" [(ngModel)]="checkOut" [min]="checkIn" required />
        </label>
        <label class="compact-field">
          <span>Rooms required</span>
          <input type="number" name="roomsRequired" min="1" max="20" [(ngModel)]="roomsRequired" required />
        </label>
        <label>
          <span>Room type</span>
          <select name="roomTypeFilter" [(ngModel)]="roomTypeFilter">
            <option value="all">All room types</option>
            <option *ngFor="let roomType of roomTypes" [value]="roomType.id">{{ roomType.name }}</option>
          </select>
        </label>
        <button type="submit" [disabled]="loadingAvailability">
          {{ loadingAvailability ? 'Searching...' : 'Search availability' }}
        </button>
      </form>

      <div class="date-summary">
        <span>{{ formatDateLabel(checkIn) }} — {{ formatDateLabel(checkOut) }}</span>
        <span>{{ roomsRequired }} {{ roomsRequired === 1 ? 'room' : 'rooms' }} requested</span>
        <span>{{ selectedRoomTypeLabel }}</span>
      </div>

      <p class="message error" *ngIf="errorMessage">{{ errorMessage }}</p>
      <p class="message" *ngIf="loadingRoomTypes || loadingAvailability">Loading room rates and availability...</p>

      <section class="room-grid" *ngIf="!loadingRoomTypes && !loadingAvailability && !errorMessage">
        <article class="room-card" *ngFor="let roomType of displayedRoomTypes">
          <header class="card-header">
            <div>
              <h2>{{ roomType.name }}</h2>
              <p>{{ roomType.maxOccupancy }} guests max</p>
            </div>
            <div class="rate">
              <strong>₹{{ roomType.basePrice | number:'1.2-2' }}</strong>
              <span>Base rate / night</span>
            </div>
          </header>

          <div class="card-details">
            <p class="availability" [class.low]="availableRoomsFor(roomType).length < roomsRequired">
              <span class="detail-icon">✓</span>
              Available: <strong>{{ availableRoomsFor(roomType).length }}</strong>
            </p>
            <p class="room-numbers">
              <span class="detail-icon">⌂</span>
              <span *ngIf="availableRoomsFor(roomType).length">
                Room No.: {{ roomNumbersFor(roomType) }}
              </span>
              <span *ngIf="!availableRoomsFor(roomType).length">No rooms available for these dates.</span>
            </p>
          </div>
        </article>

        <p class="empty-state" *ngIf="displayedRoomTypes.length === 0 && !errorMessage">
          No active room types found.
        </p>
      </section>
    </main>
  `,
  styles: [`
    :host { display: block; min-width: 0; color: #202b3d; }
    .tariff-page { padding: 1.25rem; }
    .page-header { display: flex; align-items: center; justify-content: space-between; margin-bottom: 1rem; }
    .eyebrow { margin: 0 0 .25rem; color: #287c91; font-size: .72rem; font-weight: 700; letter-spacing: .1em; text-transform: uppercase; }
    h1 { margin: 0; font-size: 1.6rem; }
    .subtitle { margin: .35rem 0 0; color: #64748b; font-size: .9rem; }
    .search-panel { display: grid; grid-template-columns: 1fr 1fr .8fr 1.2fr auto; align-items: end; gap: .75rem; padding: 1rem; border-radius: 6px; background: #286584; color: #fff; }
    label { display: grid; gap: .35rem; min-width: 0; font-size: .78rem; font-weight: 600; }
    input, select { box-sizing: border-box; width: 100%; min-width: 0; height: 38px; padding: .4rem .55rem; border: 1px solid #d5dee8; border-radius: 4px; background: #fff; color: #243247; font: inherit; }
    button { height: 38px; padding: 0 1rem; border: 0; border-radius: 4px; background: #14a2ae; color: #fff; font-weight: 700; white-space: nowrap; cursor: pointer; }
    button:disabled { opacity: .65; cursor: wait; }
    .date-summary { display: flex; flex-wrap: wrap; gap: .45rem 1.5rem; margin: .9rem 0 1rem; padding: .75rem 1rem; border-left: 4px solid #2c8296; background: #edf4f8; color: #44566b; font-size: .84rem; }
    .date-summary span + span::before { content: '•'; margin-right: 1.5rem; color: #8ba0b1; }
    .message { margin: 1rem 0; color: #64748b; }
    .error { color: #a12622; }
    .room-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: .9rem; }
    .room-card { min-width: 0; min-height: 190px; padding: 1rem; border-left: 4px solid #70586a; background: #fff; box-shadow: 0 3px 12px rgba(15, 23, 42, .12); }
    .card-header { display: flex; align-items: flex-start; justify-content: space-between; gap: .8rem; padding-bottom: .7rem; border-bottom: 1px solid #edf0f3; }
    h2 { margin: 0; font-size: 1.05rem; font-weight: 500; }
    .card-header p { margin: .35rem 0 0; color: #788493; font-size: .78rem; }
    .rate { display: grid; flex-shrink: 0; gap: .2rem; text-align: right; }
    .rate strong { color: #a23c3c; font-size: 1.05rem; }
    .rate span { color: #788493; font-size: .7rem; }
    .card-details { display: grid; gap: .65rem; padding-top: .8rem; }
    .card-details p { display: flex; align-items: flex-start; gap: .5rem; margin: 0; color: #667381; font-size: .83rem; line-height: 1.45; }
    .availability strong { color: #24844c; }
    .availability.low strong { color: #a23c3c; }
    .detail-icon { flex: 0 0 1rem; color: #378e58; font-weight: 700; text-align: center; }
    .room-numbers .detail-icon { color: #70586a; }
    .empty-state { grid-column: 1 / -1; margin: 0; padding: 2rem; border-radius: 6px; background: #fff; color: #64748b; text-align: center; }
    @media (max-width: 900px) { .room-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } .search-panel { grid-template-columns: repeat(2, minmax(0, 1fr)); } .search-panel button { grid-column: 1 / -1; } }
    @media (max-width: 560px) { .tariff-page { padding: .75rem; } .room-grid, .search-panel { grid-template-columns: 1fr; } .search-panel button { grid-column: auto; } }
  `]
})
export class RoomTariffComponent implements OnInit {
  roomTypes: RoomTypeDto[] = [];
  availableRooms: Room[] = [];
  checkIn = this.formatDate(new Date());
  checkOut = this.formatDate(this.nextDay());
  roomsRequired = 1;
  roomTypeFilter = 'all';
  loadingRoomTypes = true;
  loadingAvailability = false;
  errorMessage = '';

  constructor(
    private readonly roomTypeService: RoomTypeService,
    private readonly roomService: RoomService
  ) {}

  ngOnInit(): void {
    this.roomTypeService.getAll().subscribe({
      next: (response: ApiResponseDto<RoomTypeDto[]>) => {
        if (!response.success) {
          this.errorMessage = response.message || 'Unable to load room types and base rates.';
        } else {
          this.roomTypes = (response.data ?? []).filter(roomType => roomType.isActive);
        }
        this.loadingRoomTypes = false;
      },
      error: () => {
        this.errorMessage = 'Unable to load room types and base rates.';
        this.loadingRoomTypes = false;
      }
    });

    this.loadAvailability();
  }

  get displayedRoomTypes(): RoomTypeDto[] {
    return this.roomTypeFilter === 'all'
      ? this.roomTypes
      : this.roomTypes.filter(roomType => roomType.id === Number(this.roomTypeFilter));
  }

  get selectedRoomTypeLabel(): string {
    return this.roomTypeFilter === 'all'
      ? 'All room types'
      : this.roomTypes.find(roomType => roomType.id === Number(this.roomTypeFilter))?.name ?? 'Selected room type';
  }

  loadAvailability(): void {
    if (!this.checkIn || !this.checkOut || this.checkOut <= this.checkIn) {
      this.errorMessage = 'Check-out date must be later than check-in date.';
      return;
    }

    if (!Number.isInteger(Number(this.roomsRequired)) || Number(this.roomsRequired) < 1 || Number(this.roomsRequired) > 20) {
      this.errorMessage = 'Rooms required must be between 1 and 20.';
      return;
    }

    this.errorMessage = '';
    this.loadingAvailability = true;
    this.roomService.getAvailableRooms(this.checkIn, this.checkOut).subscribe({
      next: rooms => {
        this.availableRooms = rooms;
        this.loadingAvailability = false;
      },
      error: error => {
        this.errorMessage = error?.error?.message ?? 'Unable to load room availability.';
        this.loadingAvailability = false;
      }
    });
  }

  availableRoomsFor(roomType: RoomTypeDto): Room[] {
    return this.availableRooms
      .filter(room => room.roomTypesId === roomType.id)
      .sort((left, right) => left.roomNumber.localeCompare(right.roomNumber, undefined, { numeric: true }));
  }

  roomNumbersFor(roomType: RoomTypeDto): string {
    return this.availableRoomsFor(roomType).map(room => room.roomNumber).join(', ');
  }

  formatDateLabel(value: string): string {
    const [year, month, day] = value.split('-');
    return year && month && day ? `${day}/${month}/${year}` : value;
  }

  private nextDay(): Date {
    const tomorrow = new Date();
    tomorrow.setDate(tomorrow.getDate() + 1);
    return tomorrow;
  }

  private formatDate(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }
}
