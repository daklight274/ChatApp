# ChatApp — Real-time Chat API

Hệ thống chat realtime được xây dựng bằng **ASP.NET Core 8** + **SignalR** theo mô hình Clean Architecture — cho phép người dùng tạo phòng chat, nhắn tin trực tiếp, theo dõi trạng thái online và nhận typing indicator theo thời gian thực.

---

## Mục lục

- [Giới thiệu](#giới-thiệu)
- [Tính năng](#tính-năng)
- [Kiến trúc hệ thống](#kiến-trúc-hệ-thống)
- [Công nghệ sử dụng](#công-nghệ-sử-dụng)
- [Cấu trúc project](#cấu-trúc-project)
- [Thiết kế Database](#thiết-kế-database)
- [Cài đặt và chạy local](#cài-đặt-và-chạy-local)
- [SignalR Hub Reference](#signalr-hub-reference)
- [REST API Reference](#rest-api-reference)
- [Luồng xử lý](#luồng-xử-lý)
- [Online Status & Redis](#online-status--redis)
- [Redis Backplane](#redis-backplane)
- [Biến môi trường](#biến-môi-trường)

---

## Giới thiệu

ChatApp là ứng dụng chat realtime tương tự Slack hay Discord — người dùng tạo tài khoản, tạo hoặc tham gia phòng chat, nhắn tin và nhận tin nhắn ngay lập tức mà không cần refresh trang.

Điểm khác biệt kỹ thuật chính so với ứng dụng web thông thường: thay vì client phải liên tục gọi API để kiểm tra tin nhắn mới (polling), **server chủ động đẩy dữ liệu xuống client** qua WebSocket thông qua SignalR. Điều này giúp tin nhắn xuất hiện ngay lập tức, tiết kiệm băng thông và giảm tải server.

### Ví dụ thực tế

```
User A mở app, đăng nhập → kết nối WebSocket với server
User B mở app, đăng nhập → kết nối WebSocket với server

User A gõ "Xin chào" → nhấn Enter
        ↓
Server nhận message → lưu vào SQL Server
        ↓
Server broadcast message xuống tất cả member trong phòng
        ↓
User B nhận message ngay lập tức (< 50ms) — không cần reload
```

---

## Tính năng

### Authentication
- Đăng ký tài khoản với tên hiển thị, email, password
- Đăng nhập trả về JWT token
- JWT token được truyền qua WebSocket connection để xác thực SignalR

### Quản lý phòng chat
- Tạo phòng chat (public hoặc private)
- Tham gia phòng bằng Room ID
- Rời phòng
- Xem danh sách phòng đã tham gia
- Người tạo phòng tự động trở thành Admin

### Nhắn tin realtime
- Gửi và nhận tin nhắn realtime qua WebSocket
- Tin nhắn được lưu vào DB — không mất khi restart server
- Load lịch sử chat với cursor-based pagination
- Xóa tin nhắn (soft delete — hiển thị "Tin nhắn đã bị xóa")
- Giới hạn 2000 ký tự mỗi tin nhắn

### Online Status
- Tự động đánh dấu online khi kết nối
- Tự động đánh dấu offline khi ngắt kết nối
- Heartbeat mỗi 30 giây để duy trì trạng thái online
- Xem ai đang online trong phòng theo thời gian thực

### Typing Indicator
- Hiển thị "UserX đang gõ..." khi người dùng đang nhập
- Tự động tắt sau 3 giây không gõ
- Không hiển thị với chính người đang gõ

### Read Receipt
- Đánh dấu đã đọc tin nhắn trong phòng
- Lưu lại thời điểm đọc cuối cùng

---

## Kiến trúc hệ thống

Dự án áp dụng **Clean Architecture** với 4 layer tách biệt hoàn toàn:

```
┌──────────────────────────────────────────────────┐
│                  ChatApp.Api                      │
│  Controllers · ChatHub · Middleware · Program.cs  │
├──────────────────────────────────────────────────┤
│              ChatApp.Application                  │
│    Interfaces · Services · DTOs                   │
├──────────────────────────────────────────────────┤
│               ChatApp.Domain                      │
│         Entities · Enums (không phụ thuộc gì)    │
├──────────────────────────────────────────────────┤
│            ChatApp.Infrastructure                 │
│   AppDbContext · Migrations · OnlineService       │
└──────────────────────────────────────────────────┘
```

### Nguyên tắc phụ thuộc

```
Api           → biết Application
Application   → biết Domain
Infrastructure → biết Application
Domain        → KHÔNG biết gì cả (core thuần túy)
```

Nhờ cấu trúc này, có thể thay thế SQL Server bằng PostgreSQL hay Redis bằng Memcached mà không cần sửa business logic.

### So sánh HTTP vs WebSocket

```
HTTP (REST API — dùng cho auth, room management):

  Client ──── Request ────► Server
  Client ◄─── Response ─── Server
  (kết nối đóng sau mỗi request)

WebSocket (SignalR — dùng cho chat):

  Client ◄──── Connection (giữ mãi) ────► Server
  Client ◄── Push message bất cứ lúc ─── Server
  Client ──── Send message ────────────► Server
  (kết nối duy trì suốt phiên làm việc)
```

---

## Công nghệ sử dụng

| Công nghệ | Phiên bản | Mục đích |
|---|---|---|
| ASP.NET Core | 8.0 | Web API và SignalR Host |
| SignalR | 8.0 | WebSocket realtime communication |
| Entity Framework Core | 8.0 | ORM — tương tác SQL Server |
| SQL Server | 2022 | Lưu trữ user, phòng, tin nhắn |
| Redis | 7.x | Online status + SignalR Backplane |
| StackExchange.Redis | 2.7.x | Redis client cho .NET |
| ASP.NET Identity | 8.0 | Quản lý user, hash password |
| JWT Bearer | 8.0 | Xác thực REST API và SignalR |
| Serilog | 3.x | Structured logging |
| Docker | latest | Container hóa ứng dụng |
| Swagger / OpenAPI | 6.x | Tài liệu REST API |

---

## Cấu trúc project

```
ChatApp/
├── .env                                      # Biến môi trường local (không push git)
├── .env.example                              # Mẫu biến môi trường
├── .gitignore
├── .dockerignore
├── docker-compose.yml
├── ChatApp.sln
├── chat-ui.html                              # Giao diện chat (mở bằng browser)
│
├── ChatApp.Api/
│   ├── Controllers/
│   │   ├── AuthController.cs                 # POST /auth/register, /auth/login
│   │   ├── RoomsController.cs                # CRUD phòng chat, join, leave, members
│   │   └── MessagesController.cs             # GET lịch sử, POST đánh dấu đã đọc
│   ├── Hubs/
│   │   └── ChatHub.cs                        # SignalR Hub — xử lý realtime events
│   ├── Dockerfile
│   └── Program.cs
│
├── ChatApp.Application/
│   ├── Interfaces/
│   │   ├── IAuthService.cs
│   │   ├── IRoomService.cs
│   │   ├── IMessageService.cs
│   │   └── IOnlineService.cs
│   └── Services/
│       ├── AuthService.cs
│       ├── RoomService.cs
│       └── MessageService.cs
│
├── ChatApp.Domain/
│   └── Entities/
│       ├── User.cs                           # Kế thừa IdentityUser, thêm DisplayName
│       ├── Room.cs                           # Phòng chat, public/private
│       ├── Message.cs                        # Tin nhắn, soft delete
│       └── RoomMember.cs                     # Quan hệ User-Room, role, LastReadAt
│
└── ChatApp.Infrastructure/
    ├── Persistence/
    │   ├── AppDbContext.cs                   # EF Core context, cấu hình relationships
    │   ├── AppDbContextFactory.cs            # Design-time factory cho migration
    │   └── Migrations/                       # Lịch sử schema DB
    └── Services/
        └── OnlineService.cs                  # Redis — set/get online status
```

---

## Thiết kế Database

### Sơ đồ quan hệ

```
Users (ASP.NET Identity)
  │
  ├── Messages (1-N)    — User gửi nhiều tin nhắn
  │
  └── RoomMembers (1-N) — User tham gia nhiều phòng
          │
          └── Rooms (N-1) — Mỗi phòng có nhiều member
                  │
                  └── Messages (1-N) — Mỗi phòng có nhiều tin nhắn
```

### Bảng `Rooms`

| Cột | Kiểu | Mô tả |
|---|---|---|
| `Id` | UNIQUEIDENTIFIER | Primary key |
| `Name` | NVARCHAR(100) | Tên phòng, bắt buộc |
| `Description` | NVARCHAR(500) | Mô tả phòng, nullable |
| `IsPrivate` | BIT | Phòng riêng tư hay public |
| `CreatedByUserId` | NVARCHAR(450) | FK → AspNetUsers — người tạo |
| `CreatedAt` | DATETIME2 | Thời điểm tạo (UTC) |

### Bảng `Messages`

| Cột | Kiểu | Mô tả |
|---|---|---|
| `Id` | UNIQUEIDENTIFIER | Primary key |
| `Content` | NVARCHAR(2000) | Nội dung tin nhắn |
| `IsDeleted` | BIT | Soft delete flag |
| `UserId` | NVARCHAR(450) | FK → AspNetUsers |
| `RoomId` | UNIQUEIDENTIFIER | FK → Rooms |
| `SentAt` | DATETIME2 | Thời điểm gửi (UTC) |

**Index composite:** `(RoomId, SentAt)` — tối ưu query lịch sử chat theo phòng và thời gian.

### Bảng `RoomMembers`

| Cột | Kiểu | Mô tả |
|---|---|---|
| `Id` | UNIQUEIDENTIFIER | Primary key |
| `UserId` | NVARCHAR(450) | FK → AspNetUsers |
| `RoomId` | UNIQUEIDENTIFIER | FK → Rooms |
| `Role` | INT | 0 = Member, 1 = Admin |
| `JoinedAt` | DATETIME2 | Thời điểm tham gia |
| `LastReadAt` | DATETIME2 (nullable) | Lần đọc cuối cùng |

**Unique index:** `(UserId, RoomId)` — mỗi user chỉ join một phòng một lần.

### Cascade Delete

| Quan hệ | Behavior | Lý do |
|---|---|---|
| Room → Messages | Cascade | Xóa phòng → xóa hết tin nhắn |
| Room → RoomMembers | Cascade | Xóa phòng → xóa hết member |
| User → Messages | Restrict | Phải xóa message trước mới xóa user được |
| User → RoomMembers | Restrict | Tránh vòng lặp cascade với SQL Server |

---

## Cài đặt và chạy local

### Yêu cầu

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- [EF Core CLI](https://learn.microsoft.com/en-us/ef/core/cli/dotnet)

```bash
dotnet tool install --global dotnet-ef
```

### Bước 1 — Clone project

```bash
git clone https://github.com/username/chatapp.git
cd chatapp
```

### Bước 2 — Tạo file `.env`

```bash
cp .env.example .env
```

Mở `.env` và điền giá trị:

```env
DB_CONNECTION_STRING=Server=localhost,1433;Database=ChatApp;User Id=sa;Password=ChatApp@1234!;TrustServerCertificate=True
```

### Bước 3 — Chạy bằng Docker Compose (khuyến nghị)

```bash
docker-compose up --build
```

Swagger tại `http://localhost:8080/swagger`
Giao diện chat: mở `chat-ui.html` bằng browser

### Bước 4 — Hoặc chạy local thuần

Khởi động SQL Server và Redis:

```bash
docker run -e "ACCEPT_EULA=Y" -e "SA_PASSWORD=ChatApp@1234!" \
  -p 1433:1433 --name sql-chat \
  -d mcr.microsoft.com/mssql/server:2022-latest

docker run -p 6379:6379 --name redis-chat -d redis:7-alpine
```

Chạy migration:

```powershell
# Windows PowerShell
$env:DB_CONNECTION_STRING = "Server=localhost,1433;Database=ChatApp;User Id=sa;Password=ChatApp@1234!;TrustServerCertificate=True"

dotnet ef migrations add InitialCreate `
  --project ChatApp.Infrastructure `
  --startup-project ChatApp.Api

dotnet ef database update `
  --project ChatApp.Infrastructure `
  --startup-project ChatApp.Api
```

```bash
# macOS / Linux
export DB_CONNECTION_STRING="Server=localhost,1433;Database=ChatApp;User Id=sa;Password=ChatApp@1234!;TrustServerCertificate=True"

dotnet ef migrations add InitialCreate \
  --project ChatApp.Infrastructure \
  --startup-project ChatApp.Api

dotnet ef database update \
  --project ChatApp.Infrastructure \
  --startup-project ChatApp.Api
```

Chạy API:

```bash
cd ChatApp.Api
dotnet run
```

---

## SignalR Hub Reference

SignalR Hub nằm tại `/hubs/chat`. Client kết nối qua WebSocket và gửi/nhận events theo cơ chế publish-subscribe.

> **Lưu ý quan trọng:** Hub URL không có prefix `/api`. REST endpoints mới có `/api`.

```
REST:    https://localhost:7125/api/rooms
SignalR: https://localhost:7125/hubs/chat   ← không có /api
```

### Xác thực với SignalR

JWT token được truyền qua query string khi kết nối:

```javascript
const connection = new signalR.HubConnectionBuilder()
    .withUrl('https://localhost:7125/hubs/chat', {
        accessTokenFactory: () => jwtToken
    })
    .build();
```

Server tự đọc token từ query string `?access_token=...` và xác thực giống HTTP header.

---

### Kết nối và ngắt kết nối

#### `OnConnectedAsync` — server xử lý tự động

Khi client kết nối:
- Đánh dấu user online trong Redis
- Tự động join lại tất cả Group (phòng) của user
- Broadcast `UserOnline` đến tất cả phòng user đang tham gia

#### `OnDisconnectedAsync` — server xử lý tự động

Khi client ngắt kết nối:
- Xóa trạng thái online khỏi Redis
- Broadcast `UserOffline` đến tất cả phòng user đang tham gia

---

### Methods — Client gọi lên Server

#### `JoinRoom(roomId)`

Tham gia SignalR Group để nhận tin nhắn của phòng.

```javascript
await connection.invoke('JoinRoom', 'room-guid-here');
```

| Tham số | Kiểu | Mô tả |
|---|---|---|
| `roomId` | string (GUID) | ID của phòng cần join |

**Server phản hồi:** Broadcast `UserJoined` đến cả phòng.

---

#### `LeaveRoom(roomId)`

Rời khỏi SignalR Group — không nhận tin nhắn nữa.

```javascript
await connection.invoke('LeaveRoom', 'room-guid-here');
```

**Server phản hồi:** Broadcast `UserLeft` đến cả phòng.

---

#### `SendMessage(roomId, content)`

Gửi tin nhắn vào phòng. Server lưu vào DB rồi broadcast cho tất cả member.

```javascript
await connection.invoke('SendMessage', 'room-guid-here', 'Xin chào!');
```

| Tham số | Kiểu | Giới hạn |
|---|---|---|
| `roomId` | string (GUID) | Phải là phòng user đang là member |
| `content` | string | 1 - 2000 ký tự, không được để trống |

**Lỗi có thể xảy ra:**
- `HubException: "Tin nhắn không được để trống."` — content rỗng
- `HubException: "Tin nhắn không được quá 2000 ký tự."` — quá dài
- `HubException: "Bạn không phải thành viên của phòng này."` — chưa join phòng

**Server phản hồi:** Broadcast `ReceiveMessage` đến cả Group.

---

#### `DeleteMessage(messageId, roomId)`

Xóa tin nhắn — chỉ xóa được tin của chính mình (soft delete).

```javascript
await connection.invoke('DeleteMessage', 'message-guid-here', 'room-guid-here');
```

**Server phản hồi:** Broadcast `MessageDeleted` đến cả Group.

---

#### `StartTyping(roomId)`

Thông báo đang gõ tin nhắn. Gọi mỗi khi user nhập ký tự.

```javascript
await connection.invoke('StartTyping', 'room-guid-here');
```

**Server phản hồi:** Broadcast `UserTyping` đến tất cả member **trừ** người đang gõ.

---

#### `StopTyping(roomId)`

Thông báo ngừng gõ. Gọi khi user xóa hết text hoặc gửi tin xong.

```javascript
await connection.invoke('StopTyping', 'room-guid-here');
```

**Server phản hồi:** Broadcast `UserStopTyping` đến cả Group.

---

#### `Heartbeat()`

Gia hạn trạng thái online trong Redis (TTL 35 giây). Gọi mỗi 30 giây.

```javascript
setInterval(async () => {
    await connection.invoke('Heartbeat');
}, 30000);
```

Không có phản hồi từ server.

---

### Events — Server đẩy xuống Client

Client lắng nghe events bằng `connection.on(eventName, handler)`.

#### `ReceiveMessage`

Nhận khi có tin nhắn mới trong phòng đang join.

```javascript
connection.on('ReceiveMessage', (message) => {
    console.log(message);
});
```

```json
{
  "id": "guid",
  "content": "Xin chào!",
  "userId": "user-guid",
  "displayName": "Nguyen Van A",
  "roomId": "room-guid",
  "sentAt": "2026-05-01T10:30:00Z"
}
```

---

#### `MessageDeleted`

Nhận khi có tin nhắn bị xóa.

```javascript
connection.on('MessageDeleted', (data) => {
    // Cập nhật UI — thay nội dung bằng "Tin nhắn đã bị xóa"
});
```

```json
{
  "messageId": "guid",
  "roomId": "room-guid",
  "deletedAt": "2026-05-01T10:31:00Z"
}
```

---

#### `UserTyping`

Nhận khi có người đang gõ trong phòng (không nhận của chính mình).

```javascript
connection.on('UserTyping', (data) => {
    showTypingIndicator(data.displayName);
});
```

```json
{
  "userId": "user-guid",
  "displayName": "Nguyen Van A",
  "roomId": "room-guid"
}
```

---

#### `UserStopTyping`

Nhận khi người dùng ngừng gõ.

```javascript
connection.on('UserStopTyping', (data) => {
    hideTypingIndicator(data.userId);
});
```

---

#### `UserOnline` / `UserOffline`

Nhận khi thành viên trong phòng thay đổi trạng thái.

```javascript
connection.on('UserOnline', (data) => {
    updateMemberStatus(data.userId, true);
});

connection.on('UserOffline', (data) => {
    updateMemberStatus(data.userId, false);
});
```

```json
{
  "userId": "user-guid",
  "displayName": "Nguyen Van A",
  "roomId": "room-guid"
}
```

---

#### `UserJoined` / `UserLeft`

Nhận khi thành viên vào hoặc rời phòng.

```javascript
connection.on('UserJoined', (data) => {
    appendSystemMessage(`${data.displayName} đã vào phòng`);
});
```

---

### Xử lý lỗi SignalR

```javascript
// Lỗi từ server (HubException)
try {
    await connection.invoke('SendMessage', roomId, content);
} catch (err) {
    console.error('Lỗi:', err.message);
}

// Mất kết nối
connection.onclose((err) => {
    console.log('Đã ngắt kết nối:', err);
});

// Đang reconnect
connection.onreconnecting((err) => {
    console.log('Đang kết nối lại...');
});

// Reconnect thành công
connection.onreconnected((connectionId) => {
    console.log('Kết nối lại thành công:', connectionId);
});
```

---

## REST API Reference

### Authentication

#### POST /api/auth/register

Tạo tài khoản mới.

**Request:**
```json
{
  "displayName": "Nguyen Van A",
  "email": "user@example.com",
  "password": "Password@123"
}
```

| Field | Bắt buộc | Mô tả |
|---|---|---|
| `displayName` | ✅ | Tên hiển thị trong chat |
| `email` | ✅ | Email hợp lệ |
| `password` | ✅ | Tối thiểu 8 ký tự, có số |

**Response (200):**
```json
{ "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..." }
```

---

#### POST /api/auth/login

Đăng nhập lấy JWT token.

**Request:**
```json
{
  "email": "user@example.com",
  "password": "Password@123"
}
```

---

### Rooms

Tất cả endpoints yêu cầu header `Authorization: Bearer {token}`.

#### GET /api/rooms

Lấy danh sách tất cả phòng public.

**Response (200):**
```json
[
  {
    "id": "guid",
    "name": "General",
    "description": "Phòng chat chung",
    "isPrivate": false,
    "memberCount": 5,
    "createdAt": "2026-05-01T00:00:00Z"
  }
]
```

---

#### GET /api/rooms/mine

Lấy danh sách phòng user đang là thành viên.

---

#### POST /api/rooms

Tạo phòng chat mới. Người tạo tự động là Admin và là member đầu tiên.

**Request:**
```json
{
  "name": "Dev Team",
  "description": "Phòng chat nhóm dev",
  "isPrivate": false
}
```

---

#### POST /api/rooms/{id}/join

Tham gia phòng chat. Trả về 400 nếu đã là member.

---

#### DELETE /api/rooms/{id}/leave

Rời phòng chat.

---

#### GET /api/rooms/{id}/members

Lấy danh sách thành viên kèm trạng thái online (kết hợp DB + Redis).

**Response (200):**
```json
[
  {
    "userId": "guid",
    "displayName": "Nguyen Van A",
    "role": "Admin",
    "joinedAt": "2026-05-01T00:00:00Z",
    "isOnline": true
  }
]
```

---

### Messages

#### GET /api/rooms/{roomId}/messages

Lấy lịch sử tin nhắn với cursor-based pagination.

```
GET /api/rooms/{roomId}/messages?before=2026-05-01T10:00:00Z&take=20
```

| Parameter | Mô tả |
|---|---|
| `before` | Lấy tin nhắn trước thời điểm này (cursor) |
| `take` | Số tin nhắn mỗi lần load (mặc định 20, tối đa 50) |

**Response (200):**
```json
{
  "messages": [
    {
      "id": "guid",
      "content": "Xin chào!",
      "userId": "user-guid",
      "displayName": "Nguyen Van A",
      "roomId": "room-guid",
      "sentAt": "2026-05-01T10:00:00Z"
    }
  ],
  "hasMore": true,
  "nextCursor": "2026-05-01T09:55:00Z"
}
```

**Cách load thêm (cuộn lên):**
```javascript
// Lần đầu — load 20 tin mới nhất
GET /rooms/{id}/messages?take=20

// Cuộn lên — dùng nextCursor từ response trước
GET /rooms/{id}/messages?before=2026-05-01T09:55:00Z&take=20
```

---

#### POST /api/rooms/{roomId}/messages/read

Đánh dấu đã đọc tất cả tin nhắn trong phòng. Cập nhật `LastReadAt` của member.

---

## Luồng xử lý

### Gửi tin nhắn

```
Client gọi connection.invoke('SendMessage', roomId, content)
                    ↓
ChatHub.SendMessage() nhận event
                    ↓
Validate: content không rỗng, không quá 2000 ký tự
                    ↓
MessageService.SaveMessageAsync() — kiểm tra user là member
                    ↓
Lưu Message vào SQL Server
                    ↓
Load lại message kèm DisplayName từ DB
                    ↓
Clients.Group(roomId).SendAsync('ReceiveMessage', messageDto)
                    ↓
TẤT CẢ client trong Group nhận event ReceiveMessage
```

### Kết nối và online status

```
Client gọi connection.start()
                    ↓
SignalR negotiation — chọn transport (WebSocket ưu tiên)
                    ↓
ChatHub.OnConnectedAsync()
                    ↓
OnlineService.SetOnlineAsync() → Redis: SET online:{userId} "DisplayName" EX 35
                    ↓
Load danh sách phòng của user từ DB
                    ↓
Với mỗi phòng:
  Groups.AddToGroupAsync(connectionId, roomId)
  Clients.Group(roomId).SendAsync('UserOnline', ...)
```

### Typing indicator

```
User bắt đầu gõ
        ↓
Client gọi connection.invoke('StartTyping', roomId)
        ↓
Server gọi Clients.OthersInGroup(roomId).SendAsync('UserTyping', ...)
        ↓
Các client khác nhận 'UserTyping' → hiển thị "UserX đang gõ..."
        ↓
(Client tự set timeout 2-3 giây)
        ↓
User ngừng gõ / gửi tin
        ↓
Client gọi connection.invoke('StopTyping', roomId)
        ↓
Server gọi Clients.OthersInGroup(roomId).SendAsync('UserStopTyping', ...)
        ↓
Các client khác tắt typing indicator
```

---

## Online Status & Redis

Online status được quản lý hoàn toàn bằng Redis, không lưu vào DB chính để đảm bảo hiệu năng.

### Cơ chế hoạt động

```
User kết nối:
  Redis: SET "online:{userId}" "{displayName}" EX 35
  TTL = 35 giây

User heartbeat (mỗi 30 giây):
  Redis: SET "online:{userId}" "{displayName}" EX 35
  → Refresh TTL, user vẫn online

User ngắt kết nối (bình thường):
  Redis: DEL "online:{userId}"
  → Xóa ngay lập tức

User mất kết nối đột ngột (internet đứt):
  OnDisconnectedAsync không được gọi ngay
  → Sau 35 giây không heartbeat, key Redis tự hết TTL
  → User tự động offline
```

### Tại sao dùng TTL 35 giây?

```
Heartbeat interval = 30 giây
TTL = 35 giây = 30s + 5s buffer

Nếu heartbeat gửi đúng lúc 30s và có độ trễ mạng ~2s
thì key vẫn còn sống khi heartbeat tiếp theo arrive
→ Không bị false offline
```

### Kiểm tra online status

```
GET /api/rooms/{id}/members

Server:
  1. Query DB → lấy danh sách userId của phòng
  2. Batch check Redis: EXISTS "online:{userId}" cho từng user
  3. Merge kết quả → trả về isOnline: true/false
```

---

## Redis Backplane

Redis Backplane giải quyết vấn đề scale khi chạy nhiều instance của API.

### Vấn đề khi không có Backplane

```
┌─────────────┐     ┌─────────────┐
│  Instance 1 │     │  Instance 2 │
│             │     │             │
│  User A ────┤     ├──── User B  │
└─────────────┘     └─────────────┘

User A gửi tin → Instance 1 broadcast
→ Instance 2 KHÔNG nhận được → User B KHÔNG thấy tin ❌
```

### Giải pháp với Redis Backplane

```
┌─────────────┐     ┌─────────────┐
│  Instance 1 │     │  Instance 2 │
│             │     │             │
│  User A ────┤     ├──── User B  │
└──────┬──────┘     └──────┬──────┘
       │                   │
       └────────┬──────────┘
                │
         ┌──────┴──────┐
         │    Redis    │
         │  (message   │
         │    bus)     │
         └─────────────┘

User A gửi tin → Instance 1 publish Redis
→ Redis fanout → Instance 2 nhận → User B nhận ✅
```

### Cấu hình Backplane

```csharp
builder.Services.AddSignalR()
    .AddStackExchangeRedis(redisConnection, options =>
    {
        options.Configuration.ChannelPrefix =
            RedisChannel.Literal("ChatApp");
    });
```

`ChannelPrefix` đảm bảo các app khác nhau dùng chung Redis server không bị lẫn lộn message với nhau.

---

## Biến môi trường

| Biến | Bắt buộc | Mô tả |
|---|---|---|
| `ConnectionStrings__Default` | ✅ | Connection string SQL Server |
| `Jwt__Secret` | ✅ | Secret key JWT (tối thiểu 32 ký tự) |
| `Jwt__ExpiryHours` | Không | Thời hạn token giờ (mặc định: 24) |
| `Redis__Connection` | ✅ | Redis connection string (VD: `localhost:6379`) |
| `ASPNETCORE_ENVIRONMENT` | Không | `Development` hoặc `Production` |

> **Lưu ý bảo mật:** File `.env` chứa secrets không được push lên git. Thêm `.env` vào `.gitignore`. Xem `.env.example` để biết các biến cần thiết.

---

## Logging

Serilog được cấu hình để log ra console với structured format. Các event quan trọng được log thủ công:

| Event | Level | Nội dung |
|---|---|---|
| User kết nối | INFO | UserId, DisplayName, ConnectionId |
| User ngắt kết nối | INFO | UserId, ConnectionId |
| Join room | INFO | UserId, RoomId |
| Leave room | INFO | UserId, RoomId |
| Message sent | INFO | UserId, RoomId, MessageId |
| Message deleted | INFO | UserId, MessageId |
| Typing | DEBUG | UserId, RoomId |
| Lỗi unhandled | ERROR | Exception full stacktrace |

**Ví dụ log output:**
```
[10:30:01 INF] POST /api/auth/login → 200 (42.1ms)
[10:30:05 INF] CONNECTED — UserId: abc123, DisplayName: Nguyen Van A
[10:30:06 INF] JOIN ROOM — UserId: abc123, RoomId: room-guid
[10:30:10 INF] MESSAGE SENT — UserId: abc123, RoomId: room-guid, MsgId: msg-guid
[10:30:15 INF] DISCONNECTED — UserId: abc123, ConnectionId: xyz
```

---

## Những điểm kỹ thuật nổi bật

**WebSocket over HTTP polling** — Thay vì client gọi API mỗi giây để kiểm tra tin mới (tốn băng thông, delay), SignalR duy trì một kết nối WebSocket liên tục. Server chủ động đẩy data xuống ngay khi có event — latency dưới 50ms trong điều kiện bình thường.

**Cursor-based Pagination** — Lịch sử tin nhắn dùng cursor (thời gian) thay vì offset pagination. Lý do: nếu có tin nhắn mới được gửi trong khi user đang load trang 2, offset pagination sẽ bỏ sót hoặc duplicate tin nhắn. Cursor pagination không có vấn đề này vì dùng thời gian tuyệt đối làm điểm neo.

**Heartbeat Pattern** — Online status có TTL 35 giây trong Redis. Client gửi heartbeat mỗi 30 giây để refresh TTL. Nếu kết nối đứt đột ngột, key tự hết hạn sau 35 giây — user tự động chuyển offline mà không cần server detect.

**Soft Delete** — Tin nhắn bị xóa không bị xóa khỏi DB mà chỉ set `IsDeleted = true` và đổi content thành "Tin nhắn đã bị xóa". Điều này đảm bảo tính toàn vẹn của lịch sử chat và tránh lỗi khi các client khác đang hiển thị tin nhắn đó.

**SignalR Groups** — Mỗi phòng chat là một SignalR Group. Tin nhắn chỉ được broadcast trong Group tương ứng, không bị lẫn sang phòng khác. Khi user connect, server tự động join lại tất cả Group của user từ DB — đảm bảo không bỏ lỡ tin nhắn ngay sau khi reconnect.
