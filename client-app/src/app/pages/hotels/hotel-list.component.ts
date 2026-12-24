import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CompanyLookupDto, CompanyService } from '../../services/company.service';
import { HotelService, HotelDto, UpdateHotelDto } from '../../services/hotel.service';

@Component({
    selector: 'app-hotel-list',
    imports: [CommonModule, ReactiveFormsModule],
    template: `
    <div class="hotels-container">
      <header class="page-header">
        <h1>Properties Management</h1>
        <button class="btn-primary" (click)="toggleForm()">
          {{ showForm ? 'Close Form' : '+ Add New Hotel' }}
        </button>
      </header>

      <section *ngIf="showForm" class="form-card">
        <h2>{{ editingHotelId ? 'Edit Hotel Settings' : 'Add New Hotel Property' }}</h2>
        <p *ngIf="errorMessage" class="error-message">{{ errorMessage }}</p>
        <form [formGroup]="form" (ngSubmit)="saveHotel()">
          <div class="form-row">
            <div class="form-group">
              <label>Company</label>
              <select formControlName="companyId" [disabled]="editingHotelId !== null">
                <option [value]="null">Select company</option>
                <option *ngFor="let company of companies" [value]="company.id">{{ company.name }}</option>
              </select>
            </div>
            <div class="form-group">
              <label>Hotel Name</label>
              <input formControlName="name" placeholder="Grand Luxe Hotel" />
            </div>
          </div>

          <div class="form-row">
            <div class="form-group">
              <label>Phone</label>
              <input formControlName="phone" placeholder="+1 234 567 890" />
            </div>
            <div class="form-group">
              <label>Rating</label>
              <input type="number" step="0.1" formControlName="rating" placeholder="4.5" />
            </div>
          </div>

          <div class="form-row">
            <div class="form-group">
              <label>Email</label>
              <input type="email" formControlName="email" placeholder="contact@hotel.com" />
            </div>
            <div class="form-group">
              <label>&nbsp;</label>
              <span></span>
            </div>
          </div>

          <div class="form-group">
            <label>Address</label>
            <input formControlName="address" placeholder="123 Ocean Drive" />
          </div>

          <div class="form-row">
            <div class="form-group">
              <label>City</label>
              <input formControlName="city" placeholder="Miami" />
            </div>
            <div class="form-group">
              <label>Country</label>
              <input formControlName="country" placeholder="USA" />
            </div>
          </div>

          <div class="form-group">
            <label>Hotel Logo URL</label>
            <input formControlName="logoUrl" placeholder="https://example.com/logo.png" />
          </div>

          <h3>Hotel Settings</h3>
          <div class="form-row">
            <div class="form-group">
              <label>Child extra-bed age cutoff</label>
              <input type="number" min="0" formControlName="childExtraBedAgeThreshold" />
            </div>
            <div class="form-group">
              <label>Child extra-bed charge</label>
              <input type="number" min="0" step="0.01" formControlName="childExtraBedCharge" />
            </div>
          </div>
          <div class="form-row">
            <div class="form-group">
              <label>Checkout grace period (minutes)</label>
              <input type="number" min="0" formControlName="checkoutGracePeriodMinutes" />
            </div>
            <div class="form-group">
              <label>Late checkout charge per hour</label>
              <input type="number" min="0" step="0.01" formControlName="checkoutHourlyCharge" />
            </div>
          </div>

          <button type="submit" class="btn-submit" [disabled]="loading || form.invalid">
            {{ loading ? 'Saving...' : editingHotelId ? 'Save Hotel' : 'Create Hotel' }}
          </button>
        </form>
      </section>

      <section class="table-card">
        <table class="data-table">
          <thead>
            <tr>
              <th>ID</th>
              <th>Property Name</th>
              <th>Location</th>
              <th>Contact</th>
              <th>Rating</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr *ngFor="let h of hotels">
              <td>#{{ h.id }}</td>
              <td><strong>{{ h.name }}</strong></td>
              <td>{{ h.city }}, {{ h.country }}</td>
              <td>{{ h.phone }} | {{ h.email }}</td>
              <td>⭐ {{ h.rating }}</td>
              <td><button type="button" class="btn-primary" (click)="editHotel(h)">Edit</button></td>
            </tr>
            <tr *ngIf="hotels.length === 0">
              <td colspan="6" class="empty-state">No hotels registered yet.</td>
            </tr>
          </tbody>
        </table>
      </section>
    </div>
  `,
    styles: [`
    .hotels-container { padding: 1.5rem; }
    .page-header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 1.5rem; }
    .btn-primary, .btn-submit { background-color: #2563eb; color: #fff; padding: 0.5rem 1rem; border-radius: 0.375rem; border: none; cursor: pointer; font-weight: 500; }
    .form-card, .table-card { background: #fff; border-radius: 0.5rem; padding: 1.5rem; box-shadow: 0 1px 3px rgba(0,0,0,0.1); margin-bottom: 1.5rem; }
    .form-row { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; }
    .form-group { margin-bottom: 1rem; display: flex; flex-direction: column; }
    .form-group label { font-weight: 500; font-size: 0.875rem; margin-bottom: 0.25rem; }
    .form-group input { padding: 0.5rem; border: 1px solid #d1d5db; border-radius: 0.375rem; }
    .data-table { width: 100%; border-collapse: collapse; text-align: left; }
    .data-table th, .data-table td { padding: 0.75rem 1rem; border-bottom: 1px solid #e5e7eb; }
    .data-table th { background-color: #f9fafb; font-weight: 600; }
    .empty-state { text-align: center; color: #6b7280; padding: 2rem; }
  `]
})
export class HotelListComponent implements OnInit {
  hotels: HotelDto[] = [];
  companies: CompanyLookupDto[] = [];
  showForm = false;
  loading = false;
  editingHotelId: number | null = null;
  errorMessage = '';

  form = this.fb.group({
    companyId: [null as number | null, Validators.required],
    name: ['', Validators.required],
    address: ['', Validators.required],
    city: ['', Validators.required],
    country: ['', Validators.required],
    phone: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    rating: [5.0, [Validators.required, Validators.min(1), Validators.max(5)]],
    logoUrl: [''],
    childExtraBedAgeThreshold: [6, [Validators.required, Validators.min(0)]],
    childExtraBedCharge: [300, [Validators.required, Validators.min(0)]],
    checkoutGracePeriodMinutes: [60, [Validators.required, Validators.min(0)]],
    checkoutHourlyCharge: [0, [Validators.required, Validators.min(0)]]
  });

  constructor(
    private readonly fb: FormBuilder,
    private readonly companyService: CompanyService,
    private readonly hotelService: HotelService
  ) {}

  ngOnInit(): void {
    this.companyService.getLookup().subscribe({
      next: (companies) => this.companies = companies,
      error: () => this.companies = []
    });
    this.loadHotels();
  }

  loadHotels(): void {
    this.hotelService.getAll().subscribe((data) => (this.hotels = data));
  }

  toggleForm(): void {
    this.showForm = !this.showForm;
    this.errorMessage = '';
    if (!this.showForm) this.resetForm();
  }

  editHotel(hotel: HotelDto): void {
    this.editingHotelId = hotel.id;
    this.errorMessage = '';
    this.form.patchValue({
      companyId: hotel.companyId,
      name: hotel.name,
      address: hotel.address,
      city: hotel.city,
      country: hotel.country,
      phone: hotel.phone,
      email: hotel.email,
      rating: hotel.rating || 5,
      logoUrl: hotel.logoUrl ?? '',
      childExtraBedAgeThreshold: hotel.childExtraBedAgeThreshold,
      childExtraBedCharge: hotel.childExtraBedCharge,
      checkoutGracePeriodMinutes: hotel.checkoutGracePeriodMinutes,
      checkoutHourlyCharge: hotel.checkoutHourlyCharge
    });
    this.showForm = true;
  }

  saveHotel(): void {
    if (this.form.invalid) return;

    this.loading = true;
    const values = this.form.getRawValue();
    const settings: UpdateHotelDto = {
      name: values.name ?? '',
      address: values.address ?? '',
      city: values.city ?? '',
      country: values.country ?? '',
      phone: values.phone ?? '',
      email: values.email ?? '',
      rating: Number(values.rating ?? 5),
      logoUrl: values.logoUrl ?? null,
      childExtraBedAgeThreshold: Number(values.childExtraBedAgeThreshold ?? 6),
      childExtraBedCharge: Number(values.childExtraBedCharge ?? 300),
      checkoutGracePeriodMinutes: Number(values.checkoutGracePeriodMinutes ?? 60),
      checkoutHourlyCharge: Number(values.checkoutHourlyCharge ?? 0)
    };

    const request = this.editingHotelId
      ? this.hotelService.update(this.editingHotelId, settings)
      : this.hotelService.create({
          ...settings,
          companyId: Number(values.companyId ?? 0)
        });

    request.subscribe({
      next: () => {
        this.loading = false;
        this.showForm = false;
        this.resetForm();
        this.loadHotels();
      },
      error: error => {
        this.loading = false;
        this.errorMessage = error.error?.message ?? 'Could not save hotel settings.';
      }
    });
  }

  private resetForm(): void {
    this.editingHotelId = null;
    this.form.reset({
      companyId: null,
      name: '',
      address: '',
      city: '',
      country: '',
      phone: '',
      email: '',
      rating: 5,
      logoUrl: '',
      childExtraBedAgeThreshold: 6,
      childExtraBedCharge: 300,
      checkoutGracePeriodMinutes: 60,
      checkoutHourlyCharge: 0
    });
  }
}