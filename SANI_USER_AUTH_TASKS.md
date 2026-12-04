# Задачі для Сані — User / Auth

## Контекст

Микола вже додав частину **User**:

- `Domain/Users/User.cs`
- `Domain/Users/UserId.cs`
- `Domain/Users/UserRole.cs`
- `IUserRepository`, `IUserQueries`
- `IPasswordHasher` (інтерфейс)
- `RegisterUserCommand` + валідатор
- `UserExceptions`
- `UsersConfiguration`
- `UserRepository`
- `UserIdConverter`
- міграцію `20261204120000_AddUsers`
- тестові дані `UsersTestData`
- тести persistence і `RegisterUserCommand`

Твоя частина — **JWT, логін, `/users/me`, API-контролери, мапінг помилок і тести авторизації**.

**Не робити на цьому етапі:**

- Clerk;
- `Order`, `OrderItem`, покупки;
- оплату;
- refresh-токени;
- відновлення пароля;
- підтвердження email;
- CRUD користувачів (list/update/delete).

---

## 0. Перед стартом

```bash
git pull
dotnet build NikoStore.sln
dotnet test NikoStore.sln
```

Якщо `Api.exe` запущений — зупини його, інакше build може впасти через locked files:

```bash
taskkill /IM Api.exe /F
```

Перевір міграцію:

```bash
dotnet ef migrations list -p src/Infrastructure -s src/Api
dotnet ef migrations has-pending-model-changes -p src/Infrastructure -s src/Api
```

Має бути видно:

```text
20261204120000_AddUsers
```

Міграція створена вручну, тому якщо EF її не бачить — треба перегенерувати `AddUsers` і переконатися, що `ApplicationDbContextModelSnapshot` містить `Domain.Users.User`.

---

## 1. Пакети

Додати з **точною** версією, як у проєкті:

- `Microsoft.AspNetCore.Authentication.JwtBearer`

`IPasswordHasher` уже реалізований через PBKDF2 у `Infrastructure/Services/PasswordHasher.cs`; додатковий пакет для `PasswordHasher<T>` не потрібен.

Не оновлювати інші пакети без потреби.

---

## 2. Password hasher

Вже реалізований Миколою:

```text
src/Infrastructure/Services/PasswordHasher.cs
```

Використовує PBKDF2-SHA256, 100 000 ітерацій, salt і constant-time перевірку.

Зареєстрований у DI:

```csharp
services.AddSingleton<IPasswordHasher, PasswordHasher>();
```

Сані треба тільки використати `IPasswordHasher` у `LoginUserCommand`:

```csharp
passwordHasher.VerifyPassword(request.Password, user.PasswordHash)
```

Не реалізовувати хешер повторно.

---

## 3. JWT

### 3.1. Налаштування

Додати `JwtSettings`:

```text
src/Api/Settings/JwtSettings.cs
```

Поля:

```text
Issuer
Audience
Key
ExpiryMinutes
```

Додати в:

- `appsettings.json`;
- `appsettings.Development.json`;
- `appsettings.Test.json`.

Приклад:

```json
"Jwt": {
  "Issuer": "NIKO_STORE",
  "Audience": "NIKO_STORE_CLIENT",
  "Key": "local-dev-key-change-in-production",
  "ExpiryMinutes": 60
}
```

Додати валідацію:

- `Key` не порожній і мінімум 32 символи;
- `Issuer` і `Audience` задані;
- `ExpiryMinutes > 0`.

### 3.2. Генератор токена

Файли:

```text
src/Application/Common/Interfaces/Services/IJwtTokenGenerator.cs
src/Infrastructure/Services/JwtTokenGenerator.cs
```

Приблизний контракт:

```csharp
public sealed record AuthToken(string Token, DateTime ExpiresAt);

public interface IJwtTokenGenerator
{
    AuthToken Generate(User user);
}
```

Claims:

```text
ClaimTypes.NameIdentifier → UserId
ClaimTypes.Email          → Email
ClaimTypes.Name           → DisplayName
ClaimTypes.Role           → Role
```

Краще використовувати `ClaimTypes.*`, а не `sub`, щоб не плутатися з inbound claim mapping.

### 3.3. Program.cs

Додати:

```csharp
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => { ... });

app.UseAuthentication();
app.UseAuthorization();
```

Перевірити, що порядок middleware правильний:

```text
UseErrorHandling
UseAuthentication
UseAuthorization
UseCors
MapControllers
```

---

## 4. Login command

Файли:

```text
src/Application/Users/Commands/LoginUserCommand.cs
src/Application/Users/Commands/LoginUserCommandValidator.cs
```

Контракт:

```csharp
public sealed record LoginUserCommand(
    string Email,
    string Password) : IRequest<Either<UserException, AuthToken>>;
```

Логіка:

1. Нормалізувати email.
2. Знайти користувача через `IUserRepository.GetByEmailAsync`.
3. Якщо не знайдено — `InvalidCredentialsException`.
4. Перевірити пароль через `IPasswordHasher.VerifyPassword`.
5. Якщо неправильний — `InvalidCredentialsException`.
6. Згенерувати JWT через `IJwtTokenGenerator`.
7. Повернути `AuthToken`.

Важливо: не повертати 404 для невідомого email при логіні — тільки 401.

---

## 5. DTO

Створити:

```text
src/Api/Dtos/AuthDtos.cs
src/Api/Dtos/UserDtos.cs
```

Приблизно:

```csharp
public sealed record RegisterUserDto(
    string Email,
    string Password,
    string DisplayName);

public sealed record LoginUserDto(
    string Email,
    string Password);

public sealed record AuthTokenDto(
    string Token,
    DateTime ExpiresAt);

public sealed record UserDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    DateTime CreatedAt);

public static UserDto FromDomainModel(User user) => ...
```

`PasswordHash` у відповідь **ніколи** не включати.

---

## 6. Контролери

### AuthController

```text
src/Api/Controllers/AuthController.cs
```

Ендпоінти:

```text
POST /auth/register
POST /auth/login
```

#### POST /auth/register

- приймає `RegisterUserDto`;
- викликає `RegisterUserCommand`;
- 201 + `UserDto`;
- 400 — валідація;
- 409 — email зайнятий.

#### POST /auth/login

- приймає `LoginUserDto`;
- викликає `LoginUserCommand`;
- 200 + `AuthTokenDto`;
- 400 — валідація;
- 401 — неправильний email/пароль.

### UsersController

```text
src/Api/Controllers/UsersController.cs
```

```text
GET /users/me
```

- `[Authorize]`;
- взяти `UserId` з `ClaimTypes.NameIdentifier`;
- якщо claim немає — 401;
- знайти через `IUserQueries.GetByIdAsync`;
- 200 + `UserDto`;
- 404, якщо користувача немає.

Не приймати `userId` з query/body для `/users/me`.

---

## 7. Мапінг помилок

Файл:

```text
src/Api/Modules/Errors/UserErrorFactory.cs
```

Мапінг:

| Помилка | HTTP |
|---|---|
| `UserAlreadyExistsException` | 409 |
| `UserNotFoundException` | 404 |
| `InvalidCredentialsException` | 401 |
| `UserUnhandledException` | 500 |

Формат — `ProblemDetails`.

---

## 8. Swagger

Додати Bearer-авторизацію:

- кнопка **Authorize**;
- схема `Bearer`;
- щоб після логіна можна було вставити токен і викликати `/users/me`.

---

## 9. Тестова автентифікація

Зараз `TestAuthHandler` повертає роль `admin`, але не має `sub`/`NameIdentifier`.

Оновити:

```text
tests/Tests.Common/TestAuthHandler.cs
```

Додати claim:

```csharp
new Claim(ClaimTypes.NameIdentifier, TestUserId.ToString())
```

Додати константу:

```csharp
public static readonly Guid TestUserId = Guid.Parse("...");
```

Для тестів `/users/me`:

- створити в БД користувача з `TestUserId`;
- перевірити 200;
- перевірити, що у відповіді немає `passwordHash`.

Не ламати старі 58 тестів.

---

## 10. Тести

Додати:

### Auth / register

- успішна реєстрація → 201;
- дубль email → 409;
- невалідний email → 400;
- короткий пароль → 400;
- користувач є в БД;
- пароль у БД — хеш, не відкритий текст.

### Auth / login

- успішний логін → 200 + token;
- неправильний пароль → 401;
- невідомий email → 401;
- токен має expiry;
- claims містять `NameIdentifier`, `Email`, `Role`.

### Users / me

- без токена → 401;
- з токеном → 200;
- повертає правильного користувача;
- не повертає `PasswordHash`.

### Інтеграція

- `RegisterUserCommand` + `IPasswordHasher` працюють разом;
- DI резолвить `IUserRepository`, `IUserQueries`, `IPasswordHasher`, `IJwtTokenGenerator`;
- `dotnet test` зелений;
- CI зелений.

---

## 11. Postman / документація

Додати в Postman:

- `POST /auth/register`;
- `POST /auth/login`;
- `GET /users/me`;
- автоматично зберігати token після логіна;
- Authorization: Bearer `{{token}}`.

Оновити `TZ_NIKO-STORE.md` і `README.md`:

- User/Auth;
- JWT;
- нові ендпоінти;
- ролі `Customer` / `Admin`;
- що покупки й Clerk — наступний етап.

---

## 12. Definition of Done

- [ ] `PasswordHasher` реалізовано й зареєстровано.
- [ ] JWT налаштований.
- [ ] `POST /auth/register` працює.
- [ ] `POST /auth/login` працює.
- [ ] `GET /users/me` працює тільки з токеном.
- [ ] Пароль зберігається тільки як хеш.
- [ ] Email унікальний.
- [ ] Дубль email → 409.
- [ ] Неправильний пароль/email → 401.
- [ ] Без токена `/users/me` → 401.
- [ ] У `UserDto` немає `passwordHash`.
- [ ] `AddUsers` видно в `dotnet ef migrations list`.
- [ ] `has-pending-model-changes` чистий.
- [ ] Старі тести зелені.
- [ ] Нові auth-тести зелені.
- [ ] CI зелений.
- [ ] TZ, README і Postman оновлені.
- [ ] Не додано Clerk, orders або payments.
