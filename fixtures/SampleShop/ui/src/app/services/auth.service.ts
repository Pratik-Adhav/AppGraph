import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly admin = signal(false);

  isAdmin(): boolean {
    return this.admin();
  }

  signInAsAdmin(): void {
    this.admin.set(true);
  }
}
