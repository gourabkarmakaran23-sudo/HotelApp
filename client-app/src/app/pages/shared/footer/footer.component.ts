import { Component, OnDestroy, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Subscription } from 'rxjs';
import { HotelBrandingService } from '../../../services/hotel-branding.service';

@Component({
    selector: 'app-footer',
    imports: [CommonModule],
    templateUrl: './footer.component.html',
    styleUrls: ['./footer.component.scss']
})
export class FooterComponent implements OnInit, OnDestroy {
  year = new Date().getFullYear();
  hotelName = '';
  private hotelSubscription?: Subscription;

  constructor(private readonly hotelBranding: HotelBrandingService) {}

  ngOnInit(): void {
    this.hotelSubscription = this.hotelBranding.activeHotel$.subscribe(hotel => {
      this.hotelName = hotel?.name ?? '';
    });
  }

  ngOnDestroy(): void {
    this.hotelSubscription?.unsubscribe();
  }
}
