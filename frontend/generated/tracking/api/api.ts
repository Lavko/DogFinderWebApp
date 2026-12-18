export * from './authentication.service';
import { AuthenticationService } from './authentication.service';
export * from './tracking.service';
import { TrackingService } from './tracking.service';
export const APIS = [AuthenticationService, TrackingService];
