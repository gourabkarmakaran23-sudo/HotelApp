import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { apiBaseUrl } from '../core/api-config';

@Injectable({
  providedIn: 'root'
})
export class BookingService {
  // Update port destination to match your backend web environment launchSettings.json (e.g. 5000, 5173, etc.)
 // private readonly apiUrl = 'http://localhost:5000/api/bookings'; 
   private readonly baseUrl = `${apiBaseUrl}/bookings`;
  constructor(private readonly http: HttpClient) {}

  createReservation(bookingFormPayload: any): Observable<any> {
    return this.http.post<any>(this.baseUrl, bookingFormPayload);
  }

  getGuestByMobile(mobile: string): Observable<any> {
    const params = new HttpParams().set('mobile', mobile.trim());
    return this.http.get<any>(`${this.baseUrl}/guest-by-mobile`, { params });
  }
  searchGuests(search: { mobile?: string; firstName?: string; lastName?: string; email?: string }): Observable<any[]> {
    let params = new HttpParams();
    if (search.mobile?.trim()) params = params.set('mobile', search.mobile.trim());
    if (search.firstName?.trim()) params = params.set('firstName', search.firstName.trim());
    if (search.lastName?.trim()) params = params.set('lastName', search.lastName.trim());
    if (search.email?.trim()) params = params.set('email', search.email.trim());
    return this.http.get<any[]>(`${this.baseUrl}/search-guests`, { params });
  }
   getCheckInList(): Observable<any> {
    return this.http.get(`${this.baseUrl}/checkin-list`);
  }

  searchCheckInList(searchTerm: string): Observable<any[]> {
    const params = searchTerm
      ? new HttpParams().set('searchTerm', searchTerm.trim())
      : new HttpParams();
    return this.http.get<any[]>(`${this.baseUrl}/checkin-list`, { params });
  }
  getUpcomingCheckIns() {
  return this.http.get<any[]>(
    `${this.baseUrl}/upcoming-checkins`
  );
  
}
getBookingById(id: number) {
   console.log('Fetching booking details for ID:', id);
  return this.http.get<any>(
    `${this.baseUrl}/${id}`
  );

}
getUpcomingCheckins(): Observable<any[]> {
  return this.http.get<any[]>(
    `${this.baseUrl}/upcoming-checkins`
  );
}
getUpcomingCheckIn(): Observable<any[]> {
    return this.http.get<any[]>(`${this.baseUrl}/upcoming-checkins`);
  }

checkInBooking(id: number): Observable<any> {
  return this.http.post(
    `${this.baseUrl}/${id}/checkin`,
    {}
  );
}

getBookingForEdit(id: number): Observable<any> {
  return this.http.get(
    `${this.baseUrl}/${id}/edit`
  );
}
// Assuming your base URL or API mapping environment configuration is managed here
  //private readonly apiUrl = 'api/bookingdocuments';
     private readonly apiUrl = `${apiBaseUrl}/bookingdocuments`;
/**
   * Uploads a guest identification document to the backend data server
   * @param formData The multipart form data payload containing the file and booking context parameters
   */
  uploadBookingDocument(formData: FormData): Observable<any> {
    return this.http.post(`${this.apiUrl}/upload`, formData);
  }
  updateBookingOccupants(bookingId: number, occupants: any[]): Observable<any> {
  // Matches your backend endpoint route. Replace with your exact route string if different
  return this.http.put(`${this.baseUrl}/${bookingId}/occupants`, occupants);
}

}