import { TestBed } from '@angular/core/testing';
import { RUNTIME_CONFIG } from '../config/runtime-config';
import { API_BASE } from './api-base';

describe('API_BASE', () => {
  it('is the relative v1 prefix when apiBaseUrl is empty, so the dev proxy still matches it', () => {
    TestBed.configureTestingModule({
      providers: [{ provide: RUNTIME_CONFIG, useValue: { apiBaseUrl: '', auth: { mode: 'dev' } } }],
    });

    expect(TestBed.inject(API_BASE)).toBe('/api/v1');
  });

  it('is the relative v1 prefix without a runtime config', () => {
    expect(TestBed.inject(API_BASE)).toBe('/api/v1');
  });

  it('is absolute under the Api origin when apiBaseUrl is set', () => {
    TestBed.configureTestingModule({
      providers: [
        {
          provide: RUNTIME_CONFIG,
          useValue: { apiBaseUrl: 'https://api.finguard.example', auth: { mode: 'dev' } },
        },
      ],
    });

    expect(TestBed.inject(API_BASE)).toBe('https://api.finguard.example/api/v1');
  });
});
