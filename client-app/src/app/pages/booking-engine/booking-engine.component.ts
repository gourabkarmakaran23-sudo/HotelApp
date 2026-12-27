import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { BookingService } from '../../services/booking.service';
import { CustomAlertService } from '../../services/custom-alert.service';
import { CustomAlertComponent } from '../shared/custom-alert/custom-alert.component';
import { RoomTypeService } from '../../services/room-type.service';
import { RoomService } from '../../services/room.service';
import { MasterService } from '../../services/master.service';
import { BookingRoom } from '../../models/booking.models';
import { BookingForm } from '../../models/booking.models';
import { AuthService } from '../../services/auth.service';
import { HotelService } from '../../services/hotel.service';

// interface BookingForm {
//   bookingType: string;
//   bookingReference: string;
//   soldBy: string;
//   arrivalFrom: string;
//   customerProfile: string;
//   purposeOfVisit: string;
//   remarks: string;
//   checkIn: string;
//   checkOut: string;
//   roomTypeId: number; // Matches foreign key to RoomTypes entity
//   roomType?: any;     // Optional navigation object if included
//   roomNo: string;
//   mealPlan: string;
//   extraChildAge: number;
//   adults: number;
//   children: number;
//   rentPerNight: number;
//   complimentaryPerNight: number;
//   extraCharge: number;
//   totalAmount: number;
//   billingTitle: string;
//   billingFirstName: string;
//   billingLastName: string;
//   billingMobile: string;
//   billingAddress: string;
//   email: string;
//   gstin: string;
//   paymentMode: string;
//   advanceAmount: number;
//   advanceRemarks: string;
//   sameAsCustomer: boolean;
//   primaryTitle: string;
//   primaryFirstName: string;
//   primaryLastName: string;
//   primaryMobile: string;
//   nationality: string;
// }

@Component({
    selector: 'app-booking-engine',
    imports: [CommonModule, FormsModule, CustomAlertComponent], // ← alert component imported
    templateUrl: './booking-engine.component.html',
    styleUrls: ['./booking-engine.component.scss']
})
export class BookingEngineComponent implements OnInit {

  roomNoOptions: any[] = [];
  // ── Loader state ──────────────────────────────────────────────────────────
  isLoading = false;
  roomTypesList: any[] = [];
  paymentMethods: any[] = [];
  sameDayShortStayMessage = '';
  guestVisitCount = 0;
  guestVisits: any[] = [];
  guestFound = false;
  showGuestHistoryModal = false;
  showCustomerSearchModal = false;
  isLookingUpGuest = false;
  isSearchingCustomers = false;
  customerSearchResults: any[] = [];
  customerSearch = {
    mobile: '',
    firstName: '',
    lastName: '',
    email: ''
  };
  private guestLookupRequestId = 0;
  private lastGuestLookupMobile = '';
  private mobileLookupTimer: ReturnType<typeof setTimeout> | undefined;
  private childExtraBedAgeThreshold = 6;
  private childExtraBedCharge = 300;

  isEditMode = false;
  bookingId = 0;

  mode = 'create';
  selectedBooking: any = null;

  showViewModal = false;
  // ── Dropdown data ─────────────────────────────────────────────────────────
  bookingTypes: any[] = [];
  bookingReferences: string[] = [];
  soldByNames: string[] = [];

  mealPlanOptions = [
    'Room Only',
    'Room with Breakfast and either Lunch or Dinner',
    'Room with Breakfast and Lunch and Dinner',
    'Room with Breakfast'
  ];

  billingNameTitles: string[] = [];
  childAgeOptions = Array.from({ length: 16 }, (_, i) => i);

  mealPlanRates: Record<string, number> = {
    'Room Only': 4500,
    'Room with Breakfast and either Lunch or Dinner': 6500,
    'Room with Breakfast and Lunch and Dinner': 8000,
    'Room with Breakfast': 5500
  };

  mealPlanComplimentary: Record<string, number> = {
    'Room Only': 0,
    'Room with Breakfast and either Lunch or Dinner': 1200,
    'Room with Breakfast and Lunch and Dinner': 1800,
    'Room with Breakfast': 1500
  };

  // ── Form model ──────────────────────────────────────────────────────────
  form: BookingForm = {

    bookingType: '',

    bookingReference: '',

    soldBy: '',

    arrivalFrom: '',

    customerProfile: 'Google',

    purposeOfVisit: '',

    remarks: '',

    checkIn: '',

    checkOut: '',

    rooms: [

      {

        roomTypeId: 0,

        roomType: null,

        roomNo: '',

        mealPlan: 'Room Only',

        extraChildAge: 0,

        adults: 2,

        children: 0,

        rentPerNight: 4500,

        complimentaryPerNight: 0,

        extraCharge: 0,

        totalAmount: 0,

        roomNoOptions: []
      }

    ],

    totalAmount: 0,

    billingTitle: '',

    billingFirstName: '',

    billingLastName: '',

    billingMobile: '',

    billingAddress: '',

    email: '',

    gstin: '',

    paymentMode: '',

    advanceAmount: 0,

    advanceRemarks: '',

    sameAsCustomer: true,

    primaryTitle: '',

    primaryFirstName: '',

    primaryLastName: '',

    primaryMobile: '',

    nationality: 'Indian'
  };
  constructor(
    private readonly router: Router,
    private route: ActivatedRoute,
    private readonly bookingService: BookingService,
    private roomTypeService: RoomTypeService,
    private roomService: RoomService,
    private readonly masterService: MasterService,
    private readonly authService: AuthService,
    private readonly hotelService: HotelService,
    private readonly alertService: CustomAlertService
  ) {

    this.updateCharges(0);
    this.calculateGrandTotal();
  }

  get requiresPropertySelection(): boolean {
    return this.authService.hasRole('SuperAdmin') && !this.authService.getActiveHotelId();
  }

  get propertySelectionMessage(): string {
    return 'Choose a specific property in the header to manage bookings. All Hotels is intended for consolidated reporting.';
  }

  ngOnInit(): void {
    if (!this.requiresPropertySelection) {
      this.loadRoomTypes();
      this.loadPaymentMethods();
      this.loadBookingEngineOptions();
      this.loadHotelBookingSettings();
    }
   
    // const id = this.route.snapshot.paramMap.get('id');

    // if (id) {

    //   this.isEditMode = true;

    //   this.bookingId = Number(id);

    //   this.loadBookingForEdit(this.bookingId);

    // }
     this.route.queryParams.subscribe(params => {

    const id = params['id'];

    const mode = params['mode'];

    if (id && mode === 'edit' && !this.requiresPropertySelection) {

      this.loadBookingForEdit(id);
    }
  });

  };
  loadPaymentMethods(): void {
    this.masterService.getPaymentMethods().subscribe({
      next: (methods) => {
        this.paymentMethods = (methods || []).filter(method => method.isActive);
      },
      error: (err) => {
        console.error('Failed to load payment methods:', err);
      }
    });
  }

  loadBookingEngineOptions(): void {
    this.masterService.getBookingTypes().subscribe({
      next: (types) => {
        this.bookingTypes = (types || []).filter(type => type.isActive);
        if (!this.form.bookingType && this.bookingTypes.length) {
          this.form.bookingType = this.bookingTypes[0].typeName;
        }
      },
      error: (err) => console.error('Failed to load booking types:', err)
    });

    this.masterService.getBookingEngineReferences().subscribe({
      next: (references) => {
        this.bookingReferences = references || [];
        if (!this.form.bookingReference && this.bookingReferences.length) {
          this.form.bookingReference = this.bookingReferences[0];
        }
      },
      error: (err) => console.error('Failed to load booking references:', err)
    });

    this.masterService.getBookingEngineSalespeople().subscribe({
      next: (names) => {
        this.soldByNames = names || [];
        if (!this.form.soldBy && this.soldByNames.length) {
          this.form.soldBy = this.soldByNames[0];
        }
      },
      error: (err) => console.error('Failed to load booking salespeople:', err)
    });

    this.masterService.getBookingEngineTitles().subscribe({
      next: (titles) => {
        this.billingNameTitles = titles || [];
        if (!this.form.billingTitle && this.billingNameTitles.length) {
          this.form.billingTitle = this.billingNameTitles[0];
        }
        if (!this.form.primaryTitle && this.billingNameTitles.length) {
          this.form.primaryTitle = this.billingNameTitles[0];
        }
      },
      error: (err) => console.error('Failed to load guest titles:', err)
    });
  }

  closeModal(): void {

    this.showViewModal = false;

  }
  editBooking(id: number): void {

    this.router.navigate(['/booking-engine', id]);

  }
  viewBooking(row: any): void {

    this.bookingService
      .getBookingForEdit(row.id)
      .subscribe({

        next: (data) => {

          this.selectedBooking = data;

          this.showViewModal = true;

        }

      });

  }
 loadBookingForEdit(id: number): void {

  this.bookingService
    .getBookingById(id)
    .subscribe({

      next: (res) => {

        console.log('EDIT DATA:', res);

        this.form.bookingType =
          res.bookingType;

        this.form.bookingReference =
          res.bookingReference;

        this.form.soldBy =
          res.soldBy;

        this.form.arrivalFrom =
          res.arrivalFrom;

        this.form.customerProfile =
          res.customerProfile;

        this.form.purposeOfVisit =
          res.purposeOfVisit;

        this.form.remarks =
          res.remarks;

        this.form.checkIn =
          res.checkInDate;

        this.form.checkOut =
          res.checkOutDate;

        this.form.billingFirstName =
          res.billingFirstName;

        this.form.billingLastName =
          res.billingLastName;

        this.form.billingMobile =
          res.billingMobile;

        this.form.email =
          res.email;

        this.form.rooms =
          res.rooms;
      },

      error: (err) => {

        console.error(err);

        this.alertService.error(
          'Failed to load booking.'
        );
      }
    });
}

  formatDateForInput(date: string): string {

    const d = new Date(date);

    const pad = (n: number) => n.toString().padStart(2, '0');

    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;

  }
  addRoom(): void {

    this.form.rooms.push({

      roomTypeId: 0,

      roomType: null,

      roomNo: '',

      mealPlan: 'Room Only',

      extraChildAge: 0,

      adults: 2,

      children: 0,

      rentPerNight: 0,

      complimentaryPerNight: 0,

      extraCharge: 0,

      totalAmount: 0,

      roomNoOptions: []
    });
  }

  removeRoom(index: number): void {

    this.form.rooms.splice(index, 1);

    this.calculateGrandTotal();
  }
  onRoomTypeChange(index: number): void {

    const room = this.form.rooms[index];

    if (!room.roomTypeId) {

      room.roomNoOptions = [];

      room.roomNo = '';

      return;
    }

    room.roomNo = '';
    this.refreshRoomOptions(index);
  }

  onDatesChanged(): void {
    this.recalculateAllRooms();
    this.form.rooms.forEach((_room, index) => this.refreshRoomOptions(index));
  }

  private refreshRoomOptions(index: number): void {
    const room = this.form.rooms[index];
    if (!room?.roomTypeId) return;

    const keepSelectedRoom = (rooms: any[]) => {
      room.roomNoOptions = rooms.filter(
        option => Number(option.roomTypesId ?? option.roomTypeId) === Number(room.roomTypeId)
      );
      if (!room.roomNoOptions.some(option => option.roomNumber === room.roomNo)) {
        room.roomNo = '';
      }
    };

    if (this.form.checkIn && this.form.checkOut &&
        new Date(this.form.checkOut) > new Date(this.form.checkIn)) {
      this.roomService.getAvailableRooms(this.form.checkIn, this.form.checkOut).subscribe({
        next: keepSelectedRoom,
        error: error => {
          console.error('Failed to load rooms available for the selected dates:', error);
          room.roomNoOptions = [];
          room.roomNo = '';
        }
      });
      return;
    }

    this.roomService.getRoomsByRoomType(room.roomTypeId).subscribe({
      next: keepSelectedRoom,
      error: error => {
        console.error('Failed to load rooms for the selected room type:', error);
        room.roomNoOptions = [];
        room.roomNo = '';
      }
    });
  }

  loadRoomNumbers(roomTypeId: number): void {

    this.roomService.getRoomsByRoomType(roomTypeId).subscribe({

      next: (res: any[]) => {

        this.roomNoOptions = res;

        console.log('Room Numbers:', this.roomNoOptions);

      },

      error: (err) => {

        console.error(err);

        this.roomNoOptions = [];

      }

    });

  }

  loadRoomTypes(): void {
    this.roomTypeService.getAll().subscribe({
      next: (res: any) => {
        console.log('Room Types API Response:', res);

        if (Array.isArray(res)) {
          this.roomTypesList = res;
        } else if (res && Array.isArray(res.data)) {
          this.roomTypesList = res.data; // Matches your console log: res.data holds the array
        } else if (res && Array.isArray(res.items)) {
          this.roomTypesList = res.items;
        } else if (res && res.$values) {
          this.roomTypesList = res.$values;
        } else {
          this.roomTypesList = [];
        }
      },
      error: (err) => {
        console.error('Failed to load room types:', err);
      }
    });
  }

  // ── Save ──────────────────────────────────────────────────────────────────
  saveBooking(): void {
    if (this.requiresPropertySelection) {
      this.alertService.error(this.propertySelectionMessage);
      return;
    }

    // Step 1: Run all validations first — stop if any fail
    if (!this.validateForm()) return;

    // Step 2: Recalculate charges before submission
    this.updateCharges(0);

    // Step 3: Build clean payload
    // const payload = {

    //   bookingType: this.form.bookingType,

    //   bookingReference: this.form.bookingReference,

    //   soldBy: this.form.soldBy,

    //   arrivalFrom: this.form.arrivalFrom,

    //   customerProfile: this.form.customerProfile,

    //   purposeOfVisit: this.form.purposeOfVisit,

    //   remarks: this.form.remarks,

    //   checkIn: new Date(this.form.checkIn).toISOString(),

    //   checkOut: new Date(this.form.checkOut).toISOString(),

    //   totalAmount: Number(this.form.totalAmount) || 0,

    //   billingTitle: this.form.billingTitle,

    //   billingFirstName: this.form.billingFirstName,

    //   billingLastName: this.form.billingLastName,

    //   billingMobile: this.form.billingMobile,

    //   billingAddress: this.form.billingAddress,

    //   email: this.form.email,

    //   gstin: this.form.gstin,

    //   paymentMode: this.form.paymentMode,

    //   advanceAmount: Number(this.form.advanceAmount) || 0,

    //   advanceRemarks: this.form.advanceRemarks,

    //   sameAsCustomer: this.form.sameAsCustomer,

    //   primaryTitle: this.form.primaryTitle,

    //   primaryFirstName: this.form.primaryFirstName,

    //   primaryLastName: this.form.primaryLastName,

    //   primaryMobile: this.form.primaryMobile,

    //   nationality: this.form.nationality,

    //   rooms: this.form.rooms.map(room => ({

    //     roomTypeId: Number(room.roomTypeId),

    //     roomNo: room.roomNo,

    //     mealPlan: room.mealPlan,

    //     extraChildAge: Number(room.extraChildAge) || 0,

    //     adults: Number(room.adults) || 1,

    //     children: Number(room.children) || 0,

    //     rentPerNight: Number(room.rentPerNight) || 0,

    //     complimentaryPerNight:
    //       Number(room.complimentaryPerNight) || 0,

    //     extraCharge:
    //       Number(room.extraCharge) || 0,

    //     totalAmount:
    //       Number(room.totalAmount) || 0
    //   }))
    // };

    // BUILD CLEAN PAYLOAD WITH RAW STRINGS (DECOUPLING TIMEZONE MANIPULATIONS)
  const payload = {
    bookingType: this.form.bookingType,
    bookingReference: this.form.bookingReference,
    soldBy: this.form.soldBy,
    arrivalFrom: this.form.arrivalFrom,
    customerProfile: this.form.customerProfile,
    purposeOfVisit: this.form.purposeOfVisit,
    remarks: this.form.remarks,

    // CHANGE THESE TWO LINES:
    checkIn: this.form.checkIn,   // <-- Send directly without .toISOString()
    checkOut: this.form.checkOut, // <-- Send directly without .toISOString()

    totalAmount: Number(this.form.totalAmount) || 0,
    billingTitle: this.form.billingTitle,
    billingFirstName: this.form.billingFirstName,
    billingLastName: this.form.billingLastName,
    billingMobile: this.form.billingMobile,
    billingAddress: this.form.billingAddress,
    email: this.form.email,
    gstin: this.form.gstin,
    paymentMode: this.form.paymentMode,
    advanceAmount: Number(this.form.advanceAmount) || 0,
    advanceRemarks: this.form.advanceRemarks,
    sameAsCustomer: this.form.sameAsCustomer,
    primaryTitle: this.form.primaryTitle,
    primaryFirstName: this.form.primaryFirstName,
    primaryLastName: this.form.primaryLastName,
    primaryMobile: this.form.primaryMobile,
    nationality: this.form.nationality,
    rooms: this.form.rooms.map(room => ({
      roomTypeId: Number(room.roomTypeId),
      roomNo: room.roomNo,
      mealPlan: room.mealPlan,
      extraChildAge: Number(room.extraChildAge) || 0,
      adults: Number(room.adults) || 1,
      children: Number(room.children) || 0,
      rentPerNight: Number(room.rentPerNight) || 0,
      complimentaryPerNight: Number(room.complimentaryPerNight) || 0,
      extraCharge: Number(room.extraCharge) || 0,
      totalAmount: Number(room.totalAmount) || 0
    }))
  };

    console.log('Submitting payload:', payload);

    // Step 4: Show loader, call API
    this.isLoading = true;

    this.bookingService.createReservation(payload).subscribe({
      next: (response) => {
        this.isLoading = false;

        // Show success modal; redirect ONLY after user clicks OK
        // this.alertService.success(
        //   `Booking saved successfully!\n\n` +
        //   `Reservation ID : ${response.bookingId}\n` +
        //   `Guest ID       : ${response.guestId}\n` +
        //   `Invoice ID     : ${response.invoiceId}`,
        //   () => this.router.navigate(['/booking-list'])  // ← onClose callback
        // );

        this.alertService.success('Booking Saved Successfully');

        setTimeout(() => {

          this.router.navigate(['/booking-list']);

        }, 1000);
      },
      error: (err) => {

        this.isLoading = false;

        console.log('BOOKING ERROR:', err);

        // Backend custom validation message
        let errorMessage = 'Failed to save booking.';

        if (err.error?.message) {

          errorMessage = err.error.message;

        }
        else if (err.error?.errors?.length > 0) {

          errorMessage = err.error.errors[0];

        }
        else if (typeof err.error === 'string') {

          errorMessage = err.error;

        }

        this.alertService.error(errorMessage);

      }
    });
  }

  // ── Validation ────────────────────────────────────────────────────────────
  validateForm(): boolean {
    const rules: Array<[boolean, string]> = [
      [!this.form.checkIn,
        'Check-In Date cannot be blank.'],
      [!this.form.checkOut,
        'Check-Out Date cannot be blank.'],
      [new Date(this.form.checkOut) <= new Date(this.form.checkIn),
        'Check-Out must be after Check-In.'],
      // [!this.form.roomNo?.trim(),
      //   'Please select a Room Number.'],
      // [this.form.roomTypeId <= 0,
      //   'Please select a Room Type.'],
      [!this.form.billingFirstName?.trim(),
        'Billing First Name cannot be blank.'],
      [!this.form.billingLastName?.trim(),
        'Billing Last Name cannot be blank.'],
      [!this.form.billingMobile?.trim(),
        'Billing Mobile Number cannot be blank.'],
      [!this.form.billingAddress?.trim(),
        'Billing Address cannot be blank.'],
      [!this.form.email?.trim(),
        'Email cannot be blank.'],
      [!this.form.paymentMode?.trim(),
        'Please select a Payment Mode.'],
      [this.form.advanceAmount > 0 && !this.form.advanceRemarks?.trim(),
        'Please provide remarks for the advance payment.'],
      [!this.form.sameAsCustomer && !this.form.primaryFirstName?.trim(),
        'Primary Guest First Name cannot be blank.'],
      [!this.form.sameAsCustomer && !this.form.primaryLastName?.trim(),
        'Primary Guest Last Name cannot be blank.'],
      [!this.form.sameAsCustomer && !this.form.primaryMobile?.trim(),
        'Primary Guest Mobile Number cannot be blank.'],
      [this.form.billingMobile.replace(/\D/g, '').length < 7 ||
        /^0+$/.test(this.form.billingMobile.replace(/\D/g, '')),
        'Enter a valid customer mobile number.'],
    ];
    for (const room of this.form.rooms) {

      if (room.roomTypeId <= 0) {

        this.alertService.error(
          'Please select a Room Type.'
        );

        return false;
      }

      if (!room.roomNo?.trim()) {

        this.alertService.error(
          'Please select a Room Number.'
        );

        return false;
      }
    }

    for (const [condition, message] of rules) {
      if (condition) {
        this.alertService.error(`Validation Error\n\n${message}`);
        return false;
      }
    }
    return true;
  }

  // ── Room & Charge Helpers ─────────────────────────────────────────────────



  updateCharges(index: number): void {

    const room = this.form.rooms[index];

    room.rentPerNight =
      this.mealPlanRates[room.mealPlan] ?? 0;

    room.complimentaryPerNight =
      this.mealPlanComplimentary[room.mealPlan] ?? 0;

    const nights = this.calculateNights();

    const roomCharge =
      room.rentPerNight * Math.max(1, nights);

    const extraChild =
      (
        room.extraChildAge > this.childExtraBedAgeThreshold
        &&
        room.mealPlan.includes('Breakfast')
      )
        ? this.childExtraBedCharge
        : 0;

    room.extraCharge = extraChild;

    room.totalAmount =
      roomCharge + extraChild;

    this.calculateGrandTotal();
  }

  private loadHotelBookingSettings(): void {
    const hotelId = this.authService.getActiveHotelId();
    if (!hotelId) return;

    this.hotelService.getById(hotelId).subscribe({
      next: hotel => {
        this.childExtraBedAgeThreshold = hotel.childExtraBedAgeThreshold;
        this.childExtraBedCharge = hotel.childExtraBedCharge;
        this.form.rooms.forEach((_room, index) => this.updateCharges(index));
      },
      error: error => console.error('Failed to load hotel booking settings:', error)
    });
  }

  calculateGrandTotal(): void {

    this.form.totalAmount =
      this.form.rooms.reduce(
        (sum, room) =>
          sum + (Number(room.totalAmount) || 0),
        0
      );
  }
  calculateNights(): number {
    if (!this.form.checkIn || !this.form.checkOut) return 1;
    const diff = new Date(this.form.checkOut).getTime() -
      new Date(this.form.checkIn).getTime();
    return diff > 0 ? Math.ceil(diff / (1000 * 60 * 60 * 24)) : 1;
  }



  onMealPlanChange(index: number): void {

    this.updateCharges(index);
    this.calculateGrandTotal();
  }
  onChildAgeChange(index: number): void {

    this.updateCharges(index);
    this.calculateGrandTotal();
  }
  recalculate(index: number): void {

    this.updateCharges(index);
    this.calculateGrandTotal();
  }
  recalculateAllRooms(): void {

    this.form.rooms.forEach((_, index) => {

      this.updateCharges(index);

    });

    this.calculateGrandTotal();
    this.updateSameDayShortStayMessage();
  }
  updateSameDayShortStayMessage(): void {
    if (!this.form.checkIn || !this.form.checkOut) {
      this.sameDayShortStayMessage = '';
      return;
    }

    const checkInDate = new Date(this.form.checkIn);
    const checkOutDate = new Date(this.form.checkOut);

    // Calculate difference in milliseconds
    const diffMs = checkOutDate.getTime() - checkInDate.getTime();
    
    // Check if check-in and check-out are on the same calendar date
    const isSameDay = checkInDate.toDateString() === checkOutDate.toDateString();

    // Check if the duration is short (e.g., less than or equal to 2 hours)
    const twoHoursInMs = 2 * 60 * 60 * 1000;
    const isShortStay = diffMs > 0 && diffMs <= twoHoursInMs;

    if (isSameDay && isShortStay) {
      const hours = (diffMs / (1000 * 60 * 60)).toFixed(1);
      this.sameDayShortStayMessage = `ℹ️ This is flagged as a Same-Day Short Stay (${hours} hours).`;
    } else {
      this.sameDayShortStayMessage = '';
    }
  }

  onSameAsCustomerChange(isSameAsCustomer: boolean): void {
    this.form.sameAsCustomer = isSameAsCustomer;
    if (this.form.sameAsCustomer) {
      this.copyCustomerToPrimaryGuest();
    }
  }

  onCustomerDetailsChange(): void {
    if (this.form.sameAsCustomer) {
      this.copyCustomerToPrimaryGuest();
    }
  }

  onBillingMobileChange(): void {
    const mobile = this.normalizeMobile(this.form.billingMobile);
    if (this.mobileLookupTimer) {
      clearTimeout(this.mobileLookupTimer);
      this.mobileLookupTimer = undefined;
    }
    this.guestLookupRequestId++;
    this.isLookingUpGuest = false;
    this.guestVisitCount = 0;
    this.guestVisits = [];
    this.guestFound = false;
    this.showGuestHistoryModal = false;

    if (this.lastGuestLookupMobile && mobile !== this.lastGuestLookupMobile) {
      this.form.billingTitle = '';
      this.form.billingFirstName = '';
      this.form.billingLastName = '';
      this.form.billingAddress = '';
      this.form.email = '';
      this.form.gstin = '';
      this.lastGuestLookupMobile = '';
    }

    this.onCustomerDetailsChange();

    if (mobile.length >= 7) {
      this.mobileLookupTimer = setTimeout(() => {
        this.mobileLookupTimer = undefined;
        this.findGuestByMobile();
      }, 500);
    }
  }

  findGuestByMobile(): void {
    if (this.mobileLookupTimer) {
      clearTimeout(this.mobileLookupTimer);
      this.mobileLookupTimer = undefined;
    }

    const mobile = this.normalizeMobile(this.form.billingMobile);
    if (mobile.length < 7) return;

    const requestId = ++this.guestLookupRequestId;
    this.isLookingUpGuest = true;
    this.bookingService.getGuestByMobile(mobile).subscribe({
      next: (guest) => {
        if (requestId !== this.guestLookupRequestId ||
            mobile !== this.normalizeMobile(this.form.billingMobile)) return;

        this.isLookingUpGuest = false;
        if (!guest.found) {
          this.guestVisitCount = 0;
          this.guestVisits = [];
          this.guestFound = false;
          this.showGuestHistoryModal = false;
          this.lastGuestLookupMobile = '';
          return;
        }

        this.guestFound = true;
        this.lastGuestLookupMobile = mobile;
        this.form.billingTitle = guest.title || '';
        this.form.billingFirstName = guest.firstName || '';
        this.form.billingLastName = guest.lastName || '';
        this.form.billingMobile = guest.mobile || mobile;
        this.form.billingAddress = guest.address || '';
        this.form.email = guest.email || '';
        this.form.gstin = guest.gstin || '';
        this.form.nationality = guest.nationality || 'Indian';
        this.guestVisitCount = guest.visitCount || 0;
        this.guestVisits = guest.visits || [];
        this.showGuestHistoryModal = true;
        this.onCustomerDetailsChange();
      },
      error: (error) => {
        if (requestId !== this.guestLookupRequestId ||
            mobile !== this.normalizeMobile(this.form.billingMobile)) return;

        this.isLookingUpGuest = false;
        console.error('Failed to find guest by mobile number:', error);
        const modelErrors = error.error?.errors as Record<string, string[]> | undefined;
        const validationMessage = modelErrors ? Object.values(modelErrors).flat()[0] : undefined;
        const staleLookupRoute = error.status === 400 &&
          modelErrors?.['id']?.some(message => message.includes('guest-by-mobile'));
        this.alertService.error(
          staleLookupRoute
            ? 'The booking API is out of date. Restart the backend, then try guest lookup again.'
            : error.error?.message || validationMessage || 'Could not look up guest details. Please try again.'
        );
      }
    });
  }

  private normalizeMobile(mobile: string): string {
    return (mobile || '').replace(/\D/g, '');
  }

  openCustomerSearch(): void {
    this.customerSearch = {
      mobile: this.normalizeMobile(this.form.billingMobile),
      firstName: this.form.billingFirstName,
      lastName: this.form.billingLastName,
      email: this.form.email
    };
    this.customerSearchResults = [];
    this.showCustomerSearchModal = true;
  }

  closeCustomerSearch(): void {
    this.showCustomerSearchModal = false;
  }

  searchCustomers(): void {
    this.isSearchingCustomers = true;
    this.bookingService.searchGuests(this.customerSearch).subscribe({
      next: (customers) => {
        this.customerSearchResults = customers || [];
        this.isSearchingCustomers = false;
      },
      error: (error) => {
        this.isSearchingCustomers = false;
        console.error('Failed to search customers:', error);
        this.alertService.error(error.error?.message || 'Could not search customers. Please try again.');
      }
    });
  }

  useCustomer(customer: any): void {
    this.form.billingTitle = customer.title || '';
    this.form.billingFirstName = customer.firstName || '';
    this.form.billingLastName = customer.lastName || '';
    this.form.billingMobile = customer.mobile || '';
    this.form.billingAddress = customer.address || '';
    this.form.email = customer.email || '';
    this.form.gstin = customer.gstin || '';
    this.form.nationality = customer.nationality || 'Indian';
    this.guestVisitCount = customer.visitCount || 0;
    this.guestVisits = customer.visits || [];
    this.guestFound = true;
    this.lastGuestLookupMobile = this.normalizeMobile(customer.mobile || '');
    this.showCustomerSearchModal = false;
    this.showGuestHistoryModal = true;
    this.onCustomerDetailsChange();
  }

  private copyCustomerToPrimaryGuest(): void {
    this.form.primaryTitle = this.form.billingTitle;
    this.form.primaryFirstName = this.form.billingFirstName;
    this.form.primaryLastName = this.form.billingLastName;
    this.form.primaryMobile = this.form.billingMobile;
  }

  closeGuestHistoryModal(): void {
    this.showGuestHistoryModal = false;
  }

  cancel(): void {
    this.router.navigate(['/booking-list']);
  }
}