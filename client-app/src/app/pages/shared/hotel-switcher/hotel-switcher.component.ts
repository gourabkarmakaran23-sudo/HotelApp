import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AuthService } from '../../../services/auth.service';
import { HotelService, HotelLookupDto } from '../../../services/hotel.service';
@Component({
    selector: 'app-hotel-switcher',
    imports: [CommonModule],
    template: `
    <div class="hotel-switcher" *ngIf="isSuperAdmin">
      <label for="activeHotel" style="margin-right: 8px; font-weight: bold;">Property:</label>
      <select id="activeHotel" [value]="activeHotelId ?? 0" (change)="onHotelChange($event)" [disabled]="loading || switching" style="padding: 4px 8px; border-radius: 4px;">
        <option [value]="0">🏢 All Hotels (Consolidated View)</option>
        <option *ngFor="let hotel of hotels" [value]="hotel.id">
          🏨 {{ hotel.name }}
        </option>
      </select>
      <span *ngIf="error" role="status" [title]="error">Property list unavailable</span>
    </div>
  `
})
export class HotelSwitcherComponent implements OnInit {
  isSuperAdmin = false;
  activeHotelId: number | null = null;
  hotels: HotelLookupDto[] = [];
  loading = false;
  switching = false;
  error = '';

  constructor(
    private readonly authService: AuthService,
    private readonly hotelService: HotelService
  ) {}

  ngOnInit(): void {
    this.isSuperAdmin = this.authService.hasRole('SuperAdmin');
    this.activeHotelId = this.authService.getActiveHotelId();
    if (this.isSuperAdmin) {
      this.loading = true;
      this.hotelService.getLookup(this.authService.getActiveCompanyId() ?? undefined).subscribe({
        next: hotels => {
          this.hotels = hotels;
          this.loading = false;
        },
        error: error => {
          console.error('Failed to load properties for the property switcher:', error);
          this.error = 'Could not load properties. Refresh and try again.';
          this.loading = false;
        }
      });
    }
  }

  onHotelChange(event: Event): void {
    if (this.switching) return;
    const selectedValue = Number((event.target as HTMLSelectElement).value);
    this.authService.setActiveHotel(selectedValue === 0 ? null : selectedValue);
    this.switching = true;
    window.location.reload(); // Refreshes page to re-fetch data with the new X-Hotel-Id header
  }
}