import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { App } from './app';
import { appConfig } from './app.config';

describe('DogFinder shell', () => {
  it('renders the PrimeNG tag before a route is active', async () => {
    TestBed.configureTestingModule({ providers: appConfig.providers });
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const root: HTMLElement = fixture.nativeElement;
    expect(root.querySelector('p-tag')?.textContent?.trim()).toBe('DogFinder');
  });
});
