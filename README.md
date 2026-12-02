# LabBook

Hệ thống đặt phòng học và phòng lab dành cho sinh viên.

Sinh viên xem danh sách phòng, xem lịch trống và đặt phòng theo khung giờ. Quản trị viên quản lý phòng và duyệt các yêu cầu đặt phòng. Hệ thống tự động chặn việc đặt trùng lịch.

Dự án đang được phát triển. Phần backend API đã hoàn thành (Milestone 1 đến 5), kèm bộ kiểm thử tự động. Giao diện web sẽ làm ở Milestone 6.

---

## Mục lục

1. [Tính năng](#tính-năng)
2. [Công nghệ sử dụng](#công-nghệ-sử-dụng)
3. [Cài đặt và chạy dự án](#cài-đặt-và-chạy-dự-án)
4. [Danh sách API](#danh-sách-api)
5. [Cấu trúc thư mục](#cấu-trúc-thư-mục)
6. [Lộ trình phát triển](#lộ-trình-phát-triển)

---

## Tính năng

**Đã hoàn thành**

- Thêm, sửa, xem danh sách và xem chi tiết phòng
- Ẩn phòng (xóa mềm): phòng bị ẩn không hiện trong danh sách nhưng dữ liệu vẫn được giữ lại
- Lọc phòng theo loại, sức chứa, tòa nhà; phân trang mọi danh sách
- Xem lịch đã đặt của một phòng theo ngày
- Đặt phòng theo khung giờ, tự động chặn trùng lịch và kiểm tra các quy tắc nghiệp vụ (giờ mở cửa, thời lượng, giới hạn số lượt đặt)
- Hủy lượt đặt; quản trị viên duyệt hoặc từ chối lượt đặt
- Đăng ký, đăng nhập bằng JWT, mật khẩu băm bằng BCrypt, phân quyền sinh viên / quản trị viên
- Trả lỗi theo một định dạng thống nhất (ProblemDetails)
- Kiểm thử tự động cho toàn bộ quy tắc nghiệp vụ, chạy trên PostgreSQL thật

**Đang phát triển**

- Giao diện web
- Docker hóa toàn bộ, CI/CD và triển khai

---

## Công nghệ sử dụng

| Thành phần | Công nghệ |
|---|---|
| Backend | .NET 10, ASP.NET Core Web API |
| Truy cập dữ liệu | Entity Framework Core |
| Cơ sở dữ liệu | PostgreSQL 17 (chạy bằng Docker) |
| Quản lý cơ sở dữ liệu | pgAdmin |
| Tài liệu API | OpenAPI, Swagger UI |
| Xác thực | JWT Bearer, BCrypt |
| Kiểm thử | xUnit v3, AwesomeAssertions, Testcontainers, WebApplicationFactory |

---

## Cài đặt và chạy dự án

### Yêu cầu

- [.NET 10 SDK](https://dotnet.microsoft.com/download) trở lên
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

### Cách 1: chạy bằng script (Windows)

Mở Docker Desktop, sau đó mở PowerShell tại thư mục gốc của dự án và chạy:

```powershell
powershell -ExecutionPolicy Bypass -File .\run.ps1
```

Script sẽ lần lượt khởi động cơ sở dữ liệu, tải các package cần thiết, tạo migration (nếu chưa có) và chạy API.

### Cách 2: chạy từng bước

```bash
# Bước 1: khởi động PostgreSQL và pgAdmin
docker compose up -d

# Bước 2: cài công cụ migration (chỉ cần làm một lần)
dotnet tool install --global dotnet-ef

# Bước 3: chạy API
cd src/LabBook.Api
dotnet run --launch-profile http
```

Khi chạy ở môi trường Development, API tự động áp dụng migration và thêm sẵn 5 phòng mẫu vào cơ sở dữ liệu.

### Địa chỉ sau khi chạy

| Dịch vụ | Địa chỉ | Ghi chú |
|---|---|---|
| Swagger UI | http://localhost:5209/swagger | Gọi thử API trên trình duyệt |
| pgAdmin | http://localhost:5050 | Đăng nhập: `admin@labbook.dev` / `admin` |
| PostgreSQL | `localhost:5433` | Database `labbook`, user `labbook`, mật khẩu `labbook_dev` |

Khi thêm server trong pgAdmin, dùng host `db` và cổng `5432` (pgAdmin và PostgreSQL chạy chung mạng Docker).

Các thông tin đăng nhập trên chỉ dùng cho môi trường phát triển trên máy cá nhân.

### Dừng dự án

```bash
# Dừng API: nhấn Ctrl+C trong cửa sổ đang chạy

# Dừng cơ sở dữ liệu, giữ lại dữ liệu
docker compose down

# Dừng và xóa toàn bộ dữ liệu
docker compose down -v
```

### Chạy kiểm thử

Cần bật Docker Desktop trước (không cần chạy `docker compose`). Tại thư mục gốc:

```bash
dotnet test
```

Bộ test tự bật một container PostgreSQL 17 riêng, chạy migration một lần vào database mẫu, rồi cho mỗi test một bản sao của database đó. Vì vậy các test không ảnh hưởng nhau, chạy song song được, và không đụng tới dữ liệu đang dùng ở cổng 5433. Toàn bộ mất khoảng 10 giây.

| Thư mục | Loại test | Kiểm tra gì |
|---|---|---|
| `tests/LabBook.Tests/Unit` | Unit test thuần | Quy đổi giờ Việt Nam, attribute validation. Không cần database |
| `tests/LabBook.Tests/Services` | Test tầng Service | Từng quy tắc BR-01 đến BR-08, CRUD phòng, đăng ký/đăng nhập, lọc và phân trang. Gọi thẳng service trên PostgreSQL thật |
| `tests/LabBook.Tests/Integration` | Integration test | Gửi HTTP request thật qua toàn bộ API: mã trạng thái, định dạng lỗi ProblemDetails, JWT, phân quyền |

Thời gian trong test được cố định ở 08:00 thứ Hai 07/12/2026 (giờ Việt Nam) bằng `FakeTimeProvider`, nên kết quả không phụ thuộc vào thời điểm chạy.

---

## Danh sách API

### Phòng

| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| GET | `/api/rooms` | Lấy danh sách phòng đang hoạt động |
| GET | `/api/rooms/{id}` | Lấy thông tin một phòng |
| POST | `/api/rooms` | Thêm phòng mới |
| PUT | `/api/rooms/{id}` | Cập nhật thông tin phòng |
| DELETE | `/api/rooms/{id}` | Ẩn phòng (xóa mềm) |

### Ví dụ: thêm phòng mới

Request:

```http
POST /api/rooms
Content-Type: application/json

{
  "name": "Lab 501",
  "building": "Alpha",
  "capacity": 45,
  "type": "Lab",
  "hasProjector": true
}
```

Response `201 Created`:

```json
{
  "id": 6,
  "name": "Lab 501",
  "building": "Alpha",
  "capacity": 45,
  "type": "Lab",
  "hasProjector": true,
  "isActive": true
}
```

Giá trị hợp lệ của `type`: `Lab`, `Classroom`, `MeetingRoom`.

### Mã trạng thái

| Mã | Ý nghĩa |
|---|---|
| 200 | Thành công |
| 201 | Tạo mới thành công |
| 204 | Thành công, không có dữ liệu trả về |
| 400 | Dữ liệu gửi lên không hợp lệ |
| 404 | Không tìm thấy |
| 409 | Xung đột dữ liệu, ví dụ tên phòng đã tồn tại |

---

## Cấu trúc thư mục

```
LabBook/
├── docs/
│   └── SPEC.md                 Đặc tả chi tiết dự án
├── src/
│   └── LabBook.Api/
│       ├── Common/             Xử lý lỗi dùng chung
│       ├── Controllers/        Nhận request và trả response
│       ├── Data/               DbContext, cấu hình bảng, dữ liệu mẫu, migration
│       ├── Dtos/               Dữ liệu vào và ra của API
│       ├── Entities/           Các lớp ánh xạ với bảng trong cơ sở dữ liệu
│       ├── Services/           Xử lý nghiệp vụ
│       └── Program.cs          Cấu hình và khởi động ứng dụng
├── tests/
│   └── LabBook.Tests/
│       ├── Infrastructure/     Container PostgreSQL, đồng hồ giả, dữ liệu mẫu cho test
│       ├── Unit/               Unit test thuần
│       ├── Services/           Test quy tắc nghiệp vụ ở tầng Service
│       └── Integration/        Test qua HTTP
├── docker-compose.yml          Cấu hình PostgreSQL và pgAdmin
├── run.ps1                     Script chạy nhanh trên Windows
└── LabBook.slnx
```

Luồng xử lý một request:

```
Client  ->  Controller  ->  Service  ->  DbContext (EF Core)  ->  PostgreSQL
```

- **Controller** chỉ nhận request, gọi Service và trả kết quả, không chứa logic nghiệp vụ.
- **Service** chứa toàn bộ quy tắc nghiệp vụ.
- **DbContext** chuyển các truy vấn LINQ thành câu lệnh SQL.

---

## Lộ trình phát triển

| Giai đoạn | Nội dung | Trạng thái |
|---|---|---|
| M1 | Khởi tạo dự án, quản lý phòng | Hoàn thành |
| M2 | Đặt phòng, chặn trùng lịch và các quy tắc nghiệp vụ | Hoàn thành |
| M3 | Đăng ký, đăng nhập (JWT), phân quyền | Hoàn thành |
| M4 | Lọc, phân trang, hoàn thiện xử lý lỗi | Hoàn thành |
| M5 | Kiểm thử tự động | Hoàn thành |
| M6 | Giao diện web (React, TypeScript) | Chưa bắt đầu |
| M7 | Docker hóa toàn bộ, CI/CD, triển khai | Chưa bắt đầu |

