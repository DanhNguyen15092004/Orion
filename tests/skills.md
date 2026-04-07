Chuyên gia về Testing & QA. Sử dụng skill này khi user muốn: viết unit test, integration test, E2E test, test API endpoint, mock dependencies, setup test environment, đo code coverage, viết test cho React component, kiểm tra edge cases, hay bất kỳ task nào liên quan đến kiểm thử phần mềm. Trigger khi user đề cập: test, spec, unit test, integration test, E2E, Jest, Vitest, Playwright, Cypress, mock, stub, coverage, "kiểm thử", TDD.Testing Skill
Tech Stack mặc định

Unit/Integration: Vitest (frontend) / Jest (backend)
Component test: React Testing Library
E2E: Playwright
API test: Supertest
Mock: vi.fn() / jest.fn() / MSW (Mock Service Worker)


Cấu trúc test files
src/
├── components/
│   └── UserCard/
│       ├── UserCard.tsx
│       └── UserCard.test.tsx   # Đặt test cạnh source file
├── services/
│   └── userService.test.ts
tests/
├── integration/               # Integration tests
│   └── user.test.ts
└── e2e/                       # E2E tests
    └── login.spec.ts

Unit Test — Backend Service
typescript// userService.test.ts
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { UserService } from './userService';
import { UserRepository } from './userRepository';

// Mock repository
vi.mock('./userRepository');

describe('UserService', () => {
  let userService: UserService;
  let mockUserRepo: vi.Mocked<UserRepository>;

  beforeEach(() => {
    mockUserRepo = new UserRepository() as vi.Mocked<UserRepository>;
    userService = new UserService(mockUserRepo);
  });

  describe('create', () => {
    it('should throw ConflictError if email already exists', async () => {
      mockUserRepo.findByEmail.mockResolvedValue({ id: '1', email: 'test@test.com' });

      await expect(
        userService.create({ email: 'test@test.com', password: '12345678', name: 'Test' })
      ).rejects.toThrow('Email already exists');
    });

    it('should hash password before saving', async () => {
      mockUserRepo.findByEmail.mockResolvedValue(null);
      mockUserRepo.create.mockResolvedValue({ id: '1' } as any);

      await userService.create({ email: 'new@test.com', password: 'plaintext', name: 'Test' });

      const savedData = mockUserRepo.create.mock.calls[0][0];
      expect(savedData.password).not.toBe('plaintext'); // Đã được hash
    });
  });
});

Component Test — Frontend
tsx// UserCard.test.tsx
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { UserCard } from './UserCard';
import { server } from '../mocks/server'; // MSW server
import { http, HttpResponse } from 'msw';

describe('UserCard', () => {
  it('renders user name when loaded', async () => {
    server.use(
      http.get('/api/users/1', () =>
        HttpResponse.json({ id: '1', name: 'Nguyen Van A' })
      )
    );

    render(<UserCard userId="1" />);

    // Kiểm tra loading state
    expect(screen.getByText(/loading/i)).toBeInTheDocument();

    // Kiểm tra data sau khi load
    await waitFor(() => {
      expect(screen.getByText('Nguyen Van A')).toBeInTheDocument();
    });
  });

  it('calls onDelete when delete button clicked', async () => {
    const user = userEvent.setup();
    const onDelete = vi.fn();

    render(<UserCard userId="1" onDelete={onDelete} />);
    await waitFor(() => screen.getByRole('button', { name: /delete/i }));

    await user.click(screen.getByRole('button', { name: /delete/i }));
    expect(onDelete).toHaveBeenCalledWith('1');
  });
});

Integration Test — API Endpoint
typescript// tests/integration/user.test.ts
import request from 'supertest';
import { app } from '../../src/app';
import { prisma } from '../../src/config/database';

describe('POST /api/users', () => {
  afterEach(async () => {
    await prisma.user.deleteMany(); // Clean up sau mỗi test
  });

  it('should create user and return 201', async () => {
    const response = await request(app)
      .post('/api/users')
      .send({ email: 'test@test.com', password: '12345678', name: 'Test User' });

    expect(response.status).toBe(201);
    expect(response.body.data).toMatchObject({
      email: 'test@test.com',
      name: 'Test User',
    });
    expect(response.body.data.password).toBeUndefined(); // Không leak password
  });

  it('should return 400 for invalid email', async () => {
    const response = await request(app)
      .post('/api/users')
      .send({ email: 'invalid-email', password: '12345678', name: 'Test' });

    expect(response.status).toBe(400);
    expect(response.body.error.code).toBe('VALIDATION_ERROR');
  });
});

E2E Test — Playwright
typescript// tests/e2e/login.spec.ts
import { test, expect } from '@playwright/test';

test.describe('Login flow', () => {
  test('user can login with valid credentials', async ({ page }) => {
    await page.goto('/login');

    await page.fill('[name="email"]', 'user@test.com');
    await page.fill('[name="password"]', 'password123');
    await page.click('button[type="submit"]');

    // Sau login, redirect về dashboard
    await expect(page).toHaveURL('/dashboard');
    await expect(page.getByText('Xin chào')).toBeVisible();
  });

  test('shows error for wrong password', async ({ page }) => {
    await page.goto('/login');

    await page.fill('[name="email"]', 'user@test.com');
    await page.fill('[name="password"]', 'wrongpassword');
    await page.click('button[type="submit"]');

    await expect(page.getByText('Sai email hoặc mật khẩu')).toBeVisible();
  });
});

Nguyên tắc viết test tốt

AAA Pattern: Arrange → Act → Assert
Test behavior, not implementation: Test "user thấy gì / làm gì được" thay vì test internal
Tên test rõ ràng: should [action] when [condition]
Mỗi test độc lập: Không phụ thuộc thứ tự chạy
Test edge cases: null, empty, max length, unauthorized...


Coverage target
LayerTargetBusiness logic (Service)≥ 90%API endpoints≥ 80%UI components (critical)≥ 70%Utils/helpers