import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { describe, expect, it } from 'vitest';
import { App } from './app';
import { appConfig } from './app.config';

describe('DogFinder shell', () => {
  it('renders the landing page at the root URL', async () => {
    TestBed.configureTestingModule({ providers: appConfig.providers });
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl('/');
    await fixture.whenStable();

    const root: HTMLElement = fixture.nativeElement;
    expect(root.querySelector('main h1')?.textContent).toBe('Welcome to DogFinder!');
  });
});
