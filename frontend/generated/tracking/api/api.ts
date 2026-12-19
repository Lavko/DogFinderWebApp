export * from './administration.service';
import { AdministrationService } from './administration.service';
export * from './authentication.service';
import { AuthenticationService } from './authentication.service';
export * from './tracking.service';
import { TrackingService } from './tracking.service';
export const APIS = [AdministrationService, AuthenticationService, TrackingService];
