import { AdminShell } from './app/admin-shell';
import { environment } from './environments/environment';

// Reached through this import although it is outside the admin tsconfig's include pattern.
import { buttonLabel } from '../../shared-ui/src/public-api';

console.log(new AdminShell().title, environment.apiUrl, buttonLabel('save'));
