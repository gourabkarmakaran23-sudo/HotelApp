import { Injectable } from '@angular/core';
import { Observable, catchError, distinctUntilChanged, of, shareReplay, switchMap } from 'rxjs';
import { AuthService } from './auth.service';
import { HotelDto, HotelService } from './hotel.service';

@Injectable({ providedIn: 'root' })
export class HotelBrandingService {
  readonly activeHotel$: Observable<HotelDto | null>;

  constructor(
    private readonly authService: AuthService,
    private readonly hotelService: HotelService
  ) {
    this.activeHotel$ = this.authService.activeHotel$.pipe(
      distinctUntilChanged(),
      switchMap(hotelId => {
        if (hotelId === null) return of(null);
        return this.hotelService.getById(hotelId).pipe(
          catchError(error => {
            console.error('Failed to load active property branding:', error);
            return of(null);
          })
        );
      }),
      shareReplay({ bufferSize: 1, refCount: true })
    );
  }
}
