# LabBook — Hệ thống đặt phòng học / phòng lab

> Tài liệu đặc tả dự án luyện tập. Đặt file này ở `docs/SPEC.md` trong repo.

## 1. Bài toán

Sinh viên muốn đặt phòng lab/phòng học trống để học nhóm. Hiện tại phải hỏi phòng đào tạo, dễ bị trùng lịch.
LabBook cho phép sinh viên xem phòng trống, đặt phòng theo khung giờ; admin quản lý phòng và duyệt yêu cầu.

## 2. Vai trò

| Vai trò | Làm được gì |
|---|---|
| **Student** | Xem danh sách phòng, xem lịch của phòng, đặt phòng, xem/hủy lượt đặt của mình |
| **Admin** | Mọi quyền của Student + thêm/sửa/ẩn phòng, duyệt/từ chối lượt đặt, xem tất cả lượt đặt |

## 3. Mô hình dữ liệu

### User
| Cột | Kiểu | Ghi chú |
|---|---|---|
| Id | int | PK |
| FullName | string(100) | bắt buộc |
| Email | string(100) | bắt buộc, unique |
| PasswordHash | string | không bao giờ trả về qua API |
| Role | enum | `Student`, `Admin` |
| CreatedAt | DateTime | UTC |

### Room
| Cột | Kiểu | Ghi chú |
|---|---|---|
| Id | int | PK |
| Name | string(50) | bắt buộc, unique (vd. "Lab 301") |
| Building | string(50) | vd. "Alpha" |
| Capacity | int | 1–200 |
| Type | enum | `Lab`, `Classroom`, `MeetingRoom` |
| HasProjector | bool | |
| IsActive | bool | phòng bị ẩn thì không đặt được |

### Booking
| Cột | Kiểu | Ghi chú |
|---|---|---|
| Id | int | PK |
| RoomId | int | FK → Room |
| UserId | int | FK → User |
| StartTime | DateTime | |
| EndTime | DateTime | |
| Purpose | string(200) | lý do đặt |
| Status | enum | `Pending`, `Approved`, `Rejected`, `Cancelled` |
| CreatedAt | DateTime | UTC |

Quan hệ: 1 Room – n Booking, 1 User – n Booking.

## 4. Quy tắc nghiệp vụ (phần "khó" của dự án)

| Mã | Quy tắc |
|---|---|
| BR-01 | **Không trùng lịch**: một phòng không thể có 2 lượt đặt `Pending`/`Approved` chồng giờ nhau. Hai khoảng giờ chồng nhau khi `newStart < existingEnd && newEnd > existingStart` |
| BR-02 | `EndTime` phải sau `StartTime`; thời lượng từ **30 phút đến 4 giờ** |
| BR-03 | Chỉ đặt trong khung **07:00–22:00**, không đặt giờ đã qua, tối đa **14 ngày** tới |
| BR-04 | Mỗi Student có tối đa **3 lượt đặt sắp tới** đang `Pending`/`Approved` |
| BR-05 | Không đặt phòng `IsActive = false` |
| BR-06 | Lượt đặt mới có trạng thái `Pending`; chỉ Admin chuyển sang `Approved`/`Rejected` |
| BR-07 | Chỉ chủ lượt đặt hoặc Admin được hủy, và chỉ hủy được **trước giờ bắt đầu** |
| BR-08 | Khi Admin duyệt, phải kiểm tra lại BR-01 (có thể đã có lượt khác được duyệt trước) |

## 5. API

### Auth
| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| POST | `/api/auth/register` | Public | Đăng ký tài khoản Student |
| POST | `/api/auth/login` | Public | Đăng nhập, trả về JWT |
| GET | `/api/auth/me` | Đã đăng nhập | Thông tin user hiện tại |

### Rooms
| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| GET | `/api/rooms` | Public | Danh sách phòng, lọc `?type=&minCapacity=&building=`, phân trang |
| GET | `/api/rooms/{id}` | Public | Chi tiết phòng |
| GET | `/api/rooms/{id}/schedule?date=` | Public | Các khung giờ đã được đặt trong ngày |
| POST | `/api/rooms` | Admin | Thêm phòng |
| PUT | `/api/rooms/{id}` | Admin | Sửa phòng |
| DELETE | `/api/rooms/{id}` | Admin | Ẩn phòng (soft delete: `IsActive = false`) |

### Bookings
| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| POST | `/api/bookings` | Student | Tạo lượt đặt |
| GET | `/api/bookings/my` | Student | Lượt đặt của tôi |
| GET | `/api/bookings` | Admin | Tất cả lượt đặt, lọc `?status=&roomId=&date=` |
| PATCH | `/api/bookings/{id}/cancel` | Chủ / Admin | Hủy |
| PATCH | `/api/bookings/{id}/approve` | Admin | Duyệt |
| PATCH | `/api/bookings/{id}/reject` | Admin | Từ chối |

### Mã lỗi thống nhất
- `400` dữ liệu không hợp lệ (vi phạm BR-02, BR-03…)
- `401` chưa đăng nhập · `403` không đủ quyền
- `404` không tìm thấy
- `409` xung đột (trùng lịch BR-01, quá giới hạn BR-04)

Lỗi trả về dạng ProblemDetails:
```json
{ "status": 409, "title": "Booking conflict", "detail": "Lab 301 is already booked from 09:00 to 11:00." }
```

## 6. Tech stack

- **Backend:** .NET 10, ASP.NET Core Web API (Controllers), EF Core
- **Database:** PostgreSQL chạy bằng Docker (docker-compose), provider `Npgsql.EntityFrameworkCore.PostgreSQL`
- **Auth:** JWT Bearer, mật khẩu băm bằng BCrypt
- **Test:** xUnit v3, AwesomeAssertions (bản fork mã nguồn mở của FluentAssertions), Testcontainers (PostgreSQL thật), WebApplicationFactory
- **Frontend (giai đoạn sau):** React + TypeScript + Vite + TanStack Query + Tailwind
- **DevOps (giai đoạn sau):** Docker, docker-compose, GitHub Actions

## 7. Lộ trình (milestones)

| # | Milestone | Kết quả cần có | Kiến thức luyện được |
|---|---|---|---|
| M1 | Khởi tạo + CRUD Room | Solution chạy được, Swagger gọi được 5 API Room, có migration, dữ liệu seed | Project structure, DI, EF Core, migration, DTO |
| M2 | Booking + quy tắc nghiệp vụ | Tạo/xem/hủy booking, đủ BR-01 → BR-07 | Service layer, LINQ, xử lý logic thời gian |
| M3 | Xác thực & phân quyền | Register/Login, JWT, `[Authorize(Roles = "Admin")]`, duyệt/từ chối | JWT, claims, policy |
| M4 | Hoàn thiện API | Validation, xử lý lỗi tập trung, lọc + phân trang, endpoint schedule | Middleware, ProblemDetails, IQueryable |
| M5 | Test | Unit test cho toàn bộ BR, vài integration test | xUnit, test logic nghiệp vụ |
| M6 | Frontend React | Trang đăng nhập, danh sách phòng, đặt phòng, trang admin | React, TS, gọi API, auth phía client |
| M7 | Docker + CI/CD + deploy | `docker compose up` chạy toàn bộ, GitHub Actions xanh, có link demo | Docker, CI/CD, cloud |

## 8. Cấu trúc thư mục (giai đoạn đầu)

```
LabBook/
├── docs/
│   └── SPEC.md
├── src/
│   └── LabBook.Api/
│       ├── Controllers/
│       ├── Data/            # AppDbContext, cấu hình entity, seed
│       ├── Dtos/            # request/response
│       ├── Entities/        # User, Room, Booking, enums
│       ├── Services/        # logic nghiệp vụ
│       └── Program.cs
├── tests/
│   └── LabBook.Tests/
├── .gitignore
├── docker-compose.yml   # PostgreSQL (+ pgAdmin) cho môi trường dev
├── LabBook.sln
└── README.md
```

> Ở M4–M5 có thể refactor sang Clean Architecture (tách Domain / Application / Infrastructure / Api) — chính việc refactor đó cũng là một bài học.

## 9. Quy ước làm việc

- Mỗi milestone làm trên một branch: `feature/m1-rooms`, `feature/m2-bookings`…
- Commit theo Conventional Commits: `feat:`, `fix:`, `refactor:`, `test:`, `docs:`
- Xong milestone → mở Pull Request → review → merge vào `main`
- Không commit connection string thật / secret: dùng `dotnet user-secrets`
