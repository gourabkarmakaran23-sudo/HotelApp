import { CommonModule } from '@angular/common';
import { Component, NgZone, OnDestroy, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { Subscription, timeout } from 'rxjs';
import { apiBaseUrl } from '../../core/api-config';
import { AuthService } from '../../services/auth.service';

interface BookingRow {
  id: number;
  bookingNumber: string;
  name: string;
  guestName: string;
  roomNo: string;
  checkIn: string;
  checkOut: string;
  bookingStatus: string;
  paymentStatus: string;
  amount: number;
  dueAmount: number;
}

interface RoomRow {
  id: number;
  roomNumber: string;
  roomTypeName: string;
  status: string;
  floorNo: number;
}

interface DueTransferRow {
  id: number;
  bookingNumber: string;
  targetBookingNumber: string;
  amount: number;
  remarks: string;
  createdAt: string;
}

type OperationScreen = 'cancel' | 'extended-checkout' | 'due-transfer' | 'release-room';

@Component({
  selector: 'app-reservation-operations',
  imports: [CommonModule, FormsModule],
  templateUrl: './reservation-operations.component.html',
  styleUrls: ['./reservation-operations.component.scss']
})
export class ReservationOperationsComponent implements OnInit, OnDestroy {
  screen: OperationScreen = 'cancel';
  bookings: BookingRow[] = [];
  rooms: RoomRow[] = [];
  transfers: DueTransferRow[] = [];
  loading = false;
  processing = false;
  searchText = '';
  error = '';
  message = '';
  selectedBooking: BookingRow | null = null;
  newCheckOut = '';
  sourceBookingId = 0;
  targetBookingId = 0;
  transferAmount = 0;
  transferRemarks = '';
  processingRoomId: number | null = null;
  private routeSubscription?: Subscription;
  private requestSubscription?: Subscription;

  private readonly bookingsUrl = `${apiBaseUrl}/bookings`;
  private readonly roomsUrl = `${apiBaseUrl}/Room`;

  constructor(
    private readonly route: ActivatedRoute,
    private readonly http: HttpClient,
    private readonly authService: AuthService,
    private readonly ngZone: NgZone
  ) {}

  get title(): string {
    const titles: Record<OperationScreen, string> = {
      cancel: 'Cancel Reservation',
      'extended-checkout': 'Extended Checkout',
      'due-transfer': 'Due Transfer',
      'release-room': 'Release Room'
    };
    return titles[this.screen];
  }

  get filteredBookings(): BookingRow[] {
    const query = this.searchText.trim().toLowerCase();
    if (!query) return this.bookings;
    return this.bookings.filter(booking =>
      [booking.bookingNumber, booking.guestName, booking.name, booking.roomNo]
        .some(value => String(value ?? '').toLowerCase().includes(query)));
  }

  get filteredRooms(): RoomRow[] {
    const query = this.searchText.trim().toLowerCase();
    if (!query) return this.rooms;
    return this.rooms.filter(room =>
      [room.roomNumber, room.roomTypeName, room.status]
        .some(value => String(value ?? '').toLowerCase().includes(query)));
  }

  get sourceBooking(): BookingRow | undefined {
    return this.bookings.find(booking => booking.id === Number(this.sourceBookingId));
  }

  get requiresPropertySelection(): boolean {
    return this.authService.hasRole('SuperAdmin') && !this.authService.getActiveHotelId();
  }

  get propertySelectionMessage(): string {
    return 'Choose a specific property in the header to manage bookings. All Hotels is intended for consolidated reporting.';
  }

  ngOnInit(): void {
    this.routeSubscription = this.route.data.subscribe(data => {
      const screen = data['screen'] as OperationScreen | undefined;
      if (!screen) return;

      this.requestSubscription?.unsubscribe();
      this.screen = screen;
      this.bookings = [];
      this.rooms = [];
      this.transfers = [];
      this.searchText = '';
      this.error = '';
      this.message = '';
      this.loading = false;
      this.processing = false;
      this.processingRoomId = null;
      this.selectedBooking = null;

      if (this.screen === 'release-room') this.loadRooms();
      else this.loadBookings();
    });
  }

  ngOnDestroy(): void {
    this.routeSubscription?.unsubscribe();
    this.requestSubscription?.unsubscribe();
  }

  loadBookings(): void {
    if (this.requiresPropertySelection) {
      this.error = this.propertySelectionMessage;
      this.loading = false;
      return;
    }

    this.loading = true;
    this.error = '';
    this.requestSubscription = this.http.get<BookingRow[]>(`${this.bookingsUrl}/operations`, {
      params: { screen: this.screen }
    }).pipe(
      timeout({ first: 15000 })
    ).subscribe({
      next: rows => this.ngZone.run(() => {
        this.bookings = Array.isArray(rows) ? rows : [];
        this.loading = false;
        if (this.screen === 'due-transfer') this.loadTransfers();
      }),
      error: error => this.ngZone.run(() => {
        console.error('Failed to load bookings for reservation operations:', error);
        this.error = this.errorMessage(error, 'Could not load bookings.');
        this.loading = false;
      })
    });
  }

  loadRooms(): void {
    if (this.requiresPropertySelection) {
      this.error = this.propertySelectionMessage;
      this.loading = false;
      return;
    }

    this.loading = true;
    this.error = '';
    this.requestSubscription = this.http.get<{ items?: RoomRow[] } | RoomRow[]>(`${this.roomsUrl}?pageNumber=1&pageSize=500`).pipe(
      timeout({ first: 15000 })
    ).subscribe({
      next: response => this.ngZone.run(() => {
        this.rooms = Array.isArray(response) ? response : response.items ?? [];
        this.loading = false;
      }),
      error: error => this.ngZone.run(() => {
        console.error('Failed to load rooms for room release:', error);
        this.error = this.errorMessage(error, 'Could not load rooms.');
        this.loading = false;
      })
    });
  }

  loadTransfers(): void {
    if (this.requiresPropertySelection) return;
    this.requestSubscription = this.http.get<DueTransferRow[]>(`${this.bookingsUrl}/due-transfers`).pipe(
      timeout({ first: 15000 })
    ).subscribe({
      next: rows => this.ngZone.run(() => {
        this.transfers = Array.isArray(rows) ? rows : [];
      }),
      error: error => this.ngZone.run(() => {
        console.error('Failed to load due transfer history:', error);
        this.error = this.errorMessage(error, 'Could not load due transfer history.');
      })
    });
  }

  canCancel(booking: BookingRow): boolean {
    const status = String(booking.bookingStatus ?? '').toLowerCase();
    return !this.requiresPropertySelection && (status === 'pending' || status === 'confirmed');
  }

  cancelBooking(booking: BookingRow): void {
    if (!this.canCancel(booking) || !window.confirm(`Cancel booking ${booking.bookingNumber}?`)) return;
    this.processing = true;
    this.error = '';
    this.message = '';
    this.http.post<{ message?: string }>(`${this.bookingsUrl}/${booking.id}/cancel`, {}).subscribe({
      next: result => this.ngZone.run(() => {
        this.message = result.message ?? `Booking ${booking.bookingNumber} cancelled.`;
        this.processing = false;
        this.loadBookings();
      }),
      error: error => this.ngZone.run(() => {
        this.error = this.errorMessage(error, 'Could not cancel this booking.');
        this.processing = false;
      })
    });
  }

  selectForExtension(booking: BookingRow): void {
    this.selectedBooking = booking;
    const checkout = new Date(booking.checkOut);
    this.newCheckOut = Number.isNaN(checkout.getTime()) ? '' : this.toLocalDateTime(checkout);
  }

  extendCheckout(): void {
    if (this.requiresPropertySelection || !this.selectedBooking || !this.newCheckOut) return;
    const newDate = new Date(this.newCheckOut);
    if (Number.isNaN(newDate.getTime()) || newDate <= new Date(this.selectedBooking.checkOut)) {
      this.error = 'Choose a checkout time later than the current checkout.';
      return;
    }

    this.processing = true;
    this.error = '';
    this.message = '';
    this.http.post<{ extensionCharge: number }>(
      `${this.bookingsUrl}/${this.selectedBooking.id}/extend-checkout`,
      { newCheckOut: newDate.toISOString() }
    ).subscribe({
      next: result => this.ngZone.run(() => {
        this.message = `Checkout extended. Additional charge: ${this.formatCurrency(result.extensionCharge)}.`;
        this.selectedBooking = null;
        this.processing = false;
        this.loadBookings();
      }),
      error: error => this.ngZone.run(() => {
        this.error = this.errorMessage(error, 'Could not extend checkout.');
        this.processing = false;
      })
    });
  }

  transferDue(): void {
    if (this.requiresPropertySelection) return;
    if (!this.sourceBooking || !this.targetBookingId || this.sourceBookingId === this.targetBookingId) {
      this.error = 'Choose different source and destination bookings.';
      return;
    }
    if (!Number.isFinite(this.transferAmount) || this.transferAmount <= 0 ||
      this.transferAmount > this.sourceBooking.dueAmount) {
      this.error = 'Enter an amount greater than zero and no higher than the source booking due.';
      return;
    }

    this.processing = true;
    this.error = '';
    this.message = '';
    this.http.post<{ message?: string }>(`${this.bookingsUrl}/due-transfers`, {
      sourceBookingId: this.sourceBookingId,
      targetBookingId: this.targetBookingId,
      amount: this.transferAmount,
      remarks: this.transferRemarks
    }).subscribe({
      next: result => this.ngZone.run(() => {
        this.message = result.message ?? 'Due transferred successfully.';
        this.processing = false;
        this.transferAmount = 0;
        this.transferRemarks = '';
        this.loadBookings();
      }),
      error: error => this.ngZone.run(() => {
        this.error = this.errorMessage(error, 'Could not transfer the due.');
        this.processing = false;
      })
    });
  }

  releaseRoom(room: RoomRow): void {
    if (this.requiresPropertySelection) return;
    if (String(room.status).toLowerCase() === 'occupied' ||
      !window.confirm(`Refresh the status for room ${room.roomNumber}?`)) return;
    this.processingRoomId = room.id;
    this.error = '';
    this.message = '';
    this.http.post<{ message?: string }>(`${this.roomsUrl}/${room.id}/release`, {}).subscribe({
      next: result => this.ngZone.run(() => {
        this.message = result.message ?? `Room ${room.roomNumber} status refreshed.`;
        this.processingRoomId = null;
        this.loadRooms();
      }),
      error: error => this.ngZone.run(() => {
        this.error = this.errorMessage(error, 'Could not release this room.');
        this.processingRoomId = null;
      })
    });
  }

  formatCurrency(amount: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR' }).format(amount ?? 0);
  }

  private toLocalDateTime(date: Date): string {
    const pad = (value: number) => String(value).padStart(2, '0');
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
  }

  private errorMessage(error: any, fallback: string): string {
    return error?.error?.message ?? error?.error ?? fallback;
  }
}
