import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '../../services/auth.service';
import { HotelLookupDto, HotelService } from '../../services/hotel.service';

@Component({
    selector: 'app-login',
    imports: [CommonModule, ReactiveFormsModule],
    templateUrl: './login.component.html',
    styleUrls: ['./login.component.scss']
})
export class LoginComponent implements OnInit {
  hotels: HotelLookupDto[] = [];
  propertyError = '';

  form = this.fb.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(6)]],
    selectedHotelId: [null as number | null]
  });

  error = '';
  loading = false;

  get brandName(): string {
    const hotelId = Number(this.form.controls.selectedHotelId.value);
    return this.hotels.find(hotel => hotel.id === hotelId)?.name ?? '';
  }

  constructor(
    private readonly fb: FormBuilder,
    private readonly authService: AuthService,
    private readonly router: Router,
    private readonly route: ActivatedRoute,
    private readonly hotelService: HotelService
  ) {}

  ngOnInit(): void {
    const requestedHotelId = Number(this.route.snapshot.queryParamMap.get('hotelId'));
    const activeHotelId = requestedHotelId || this.authService.getActiveHotelId();
    this.hotelService.getLookup().subscribe({
      next: hotels => {
        this.hotels = hotels;
        if (hotels.some(hotel => hotel.id === activeHotelId)) {
          this.form.controls.selectedHotelId.setValue(activeHotelId);
        } else if (hotels.length === 1) {
          this.form.controls.selectedHotelId.setValue(hotels[0].id);
        }
      },
      error: error => {
        console.error('Failed to load properties for login:', error);
        this.propertyError = 'Could not load properties. Try again before signing in.';
      }
    });
  }

 submit(): void {
  if (this.form.invalid) {
    this.form.markAllAsTouched();
    return;
  }

  this.loading = true;
  this.error = '';

  const email = this.form.value.email ?? '';
  const password = this.form.value.password ?? '';
  const selectedHotelId = this.form.value.selectedHotelId ?? null;

  this.authService.login({
    email,
    password,
    selectedHotelId
  }).subscribe({
    next: (response) => {
      this.authService.setActiveHotel(response.activeHotelId ?? null);
      this.router.navigate(['/dashboard']);
    },
    error: (err) => {
      this.error = err?.error?.message ?? 'Unable to login. Please check your credentials.';
      this.loading = false;
    }
  });
}
}