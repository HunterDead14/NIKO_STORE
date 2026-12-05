# Технічне завдання — N!KO Store REST API

**Версія 3.9** · 05.12.2026 · Микола, Олександр

---

## 1. Про проєкт

**N!KO Store** — платформа для музикантів, яка поєднує магазин інструментів, барахолку та форум. Спеціалізація на музичному обладнанні та довіра спільноти відрізняють її від звичайних інтернет-магазинів і дошок оголошень.

Це технічне завдання описує **перший етап** — REST API модуля «Магазин / каталог»: товари, категорії, зображення та характеристики. Решта модулів (барахолка, форум, адмін-панель) свідомо винесені за межі, але архітектура проєктується так, щоб додати їх пізніше без переробки ядра.

| Параметр | Значення |
|---|---|
| Проєкт | N!KO Store |
| Мета етапу | REST API каталогу: товари, категорії, зображення, характеристики |
| Платформа | ASP.NET Core (.NET 10), Clean Architecture, PostgreSQL |
| Ролі (в майбутньому) | Admin, Customer |
| Репозиторій | Уже створений: каркас рішення закомічено; далі — інкрементна історія комітів |

> Документ одночасно є й специфікацією, і робочим планом: розділи 1–12 описують «що будуємо», розділи 13–14 — «як і в якому порядку».

---

## 2. Межі роботи

**Входить у перший етап:**

- CRUD-ядро каталогу — категорії та товари.
- Зв'язок «товар ↔ категорія» (many-to-many).
- Характеристики товару як окремий value object (`specs`, jsonb).
- Завантаження та зберігання зображень товару.
- Читання каталогу: список товарів із категоріями та деталі товару.
- Відгуки на товари з рейтингом 1–5 і середнім рейтингом у деталях товару.
- Ціна товару, покупці (`User`) і замовлення (`Order` / `OrderItem`) без оплати.
- JWT-автентифікація покупця: `POST /auth/login`, `GET /users/me`, захист замовлень і профілю.
- Ролі: Admin керує каталогом і бачить усі замовлення (політика `AdminOnly`); адмін створюється автоматично в Development.
- Складські залишки з атомарним списанням при замовленні й поверненням при скасуванні.

**Поза межами першого етапу:**

- Clerk, адмін-панель з інтерфейсом, керування статусами замовлень (Confirmed / Completed).
- Оплата й доставка.
- Модуль барахолки (оголошення від користувачів).
- Форум (`Topic` / `Post`).
- Адмін-панель.

> **Про безпеку.** Автентифікації на цьому етапі немає, тому всі ендпоінти публічні — зокрема ті, що змінюють дані. Це свідоме й тимчасове обмеження; архітектура дозволяє додати авторизацію пізніше без змін у ядрі.

---

## 3. Сутності та мапінг ролей

Вимоги описують нейтральні ролі (Main, Group, Link, Attachment, Attributes). Нижче — як вони лягають на предметну область N!KO Store.

| Роль у вимогах | Сутність N!KO Store | Таблиця | Маршрут |
|---|---|---|---|
| Main (основна) | `Product` — товар | `products` | `/products` |
| Group (група) | `Category` — категорія | `categories` | `/categories` |
| Link (зв'язок) | `ProductCategory` | `product_categories` | — |
| Attachment (вкладення) | `ProductImage` — зображення | `product_images` | `/products/{id}/images` |
| Attributes (атрибути) | `ProductSpecs` (value object) | колонка `specs` (jsonb) | — |
| Розширення | `ProductReview` — відгук | `product_reviews` | `/products/{id}/reviews` |
| Розширення | `User` — покупець | `users` | `/users` |
| Розширення | `Order` — замовлення | `orders` | `/orders`, `/users/{id}/orders` |
| Розширення | `OrderItem` — позиція замовлення | `order_items` | — |

Отже, проєкт має **8 persisted-сутностей** (`Product`, `Category`, `ProductCategory`, `ProductImage`, `ProductReview`, `User`, `Order`, `OrderItem`) і **1 owned value object** (`ProductSpecs`): мінімальний склад моделі плюс розширення.

---

## 4. Доменна модель

### 4.1 Strongly-typed ids

`ProductId`, `CategoryId`, `ProductImageId`, `ProductReviewId`, `UserId`, `OrderId`, `OrderItemId` — це `record`, що обгортає `Guid`, з фабричними методами `New()` та `Empty()`. Порожній id (`Guid.Empty`) вважається невалідним.

### 4.2 Product (Main)

| Поле | Тип | Обмеження |
|---|---|---|
| `Id` | `ProductId` | PK |
| `Title` | `string` | обов'язкове, 3–255, унікальне |
| `Description` | `string` | обов'язкове, 3–500 |
| `Price` | `decimal` | обов'язкове, більше 0, до 1 000 000, два знаки після коми; `numeric(10,2)` |
| `StockQuantity` | `int` | 0–100 000; у БД check-обмеження `ck_products_stock_quantity` (≥ 0); списується при замовленні |
| `CreatedAt` | `DateTime` (UTC) | встановлюється при створенні |
| `UpdatedAt` | `DateTime?` (UTC) | заповнюється в `UpdateDetails(...)` |
| `Specs` | `ProductSpecs` | owned, jsonb |
| `Categories` | `ICollection<ProductCategory>` | many-to-many із `Category` |
| `Images` | `ICollection<ProductImage>` | one-to-many |
| `Reviews` | `ICollection<ProductReview>` | one-to-many |

### 4.3 Category (Group)

| Поле | Тип | Обмеження |
|---|---|---|
| `Id` | `CategoryId` | PK |
| `Name` | `string` | обов'язкове, максимум 255, унікальне |
| `CreatedAt` | `DateTime` (UTC) | — |

Категорії створюються, читаються й перейменовуються через `PUT /categories` (id у тілі). Видалення категорій на цьому етапі не реалізовано.

### 4.4 ProductCategory (Link)

Складений первинний ключ `(CategoryId, ProductId)`, без сурогатного ключа.

### 4.5 ProductImage (Attachment)

| Поле | Тип | Примітка |
|---|---|---|
| `Id` | `ProductImageId` | PK |
| `ProductId` | `ProductId` | FK → `products` |
| `OriginalName` | `string` | ім'я файлу від клієнта (тільки для показу) |
| `StoredExtension` | `string` | напр. `.jpg` — для формування шляху |
| `ContentType` | `string` | напр. `image/jpeg` |
| `SizeBytes` | `long` | розмір файлу |
| `SortOrder` | `int` | порядок показу в галереї |
| `CreatedAt` | `DateTime` (UTC) | — |

> Вимога фіксує `Id`, `OriginalName`, `MainId`. Ми додаємо `StoredExtension`, `ContentType`, `SizeBytes`, `SortOrder` і `CreatedAt`, бо без них неможливо ні побудувати шлях `{productId}/{imageId}{extension}`, ні коректно віддати файл клієнту.

### 4.6 ProductSpecs (value object)

Незмінний `record`; усі властивості nullable; фабрика `ProductSpecs.Empty()`. Зберігається як один jsonb-стовпець.

| Поле | Тип | Приклад |
|---|---|---|
| `Brand` | `string?` | Fender |
| `Model` | `string?` | Stratocaster Player |
| `Color` | `string?` | Sunburst |
| `Condition` | `string?` | New / Used |
| `ManufactureYear` | `int?` | 2022 |

### 4.7 Правила домену

- Приватні конструктори; створення — лише через фабрику `New(...)`.
- Приватні сетери; зміна стану — через методи поведінки (`UpdateDetails(...)`), які оновлюють `UpdatedAt`.
- Усі часові мітки — в UTC.
- Фабрики та методи поведінки не мають побічних ефектів поза межами сутності.

### 4.8 ProductReview (розширення)

| Поле | Тип | Обмеження |
|---|---|---|
| `Id` | `ProductReviewId` | PK |
| `ProductId` | `ProductId` | FK → `products`, cascade |
| `AuthorName` | `string` | обов'язкове, 2–100; унікальне в межах товару |
| `Rating` | `int` | 1–5; у БД check-обмеження `ck_product_reviews_rating` |
| `Comment` | `string` | обов'язкове, 3–1000 |
| `CreatedAt` | `DateTime` (UTC) | встановлюється при створенні |
| `UpdatedAt` | `DateTime?` (UTC) | заповнюється в `UpdateDetails(rating, comment)` |

Автор відгуку не змінюється: `UpdateDetails` міняє лише `Rating` і `Comment`. Унікальність пари `(ProductId, AuthorName)` перевіряє handler (`409`), а від гонки захищає унікальний індекс у БД.

### 4.9 User (розширення)

| Поле | Тип | Обмеження |
|---|---|---|
| `Id` | `UserId` | PK |
| `Email` | `string` | обов'язкове, до 255, унікальне; зберігається в нижньому регістрі |
| `PasswordHash` | `string` | лише хеш (PBKDF2-SHA256, сіль); у відповіді API не потрапляє |
| `DisplayName` | `string` | обов'язкове, 3–100 |
| `Role` | `UserRole` | `Customer` / `Admin`, зберігається рядком; при реєстрації — `Customer` |
| `CreatedAt` | `DateTime` (UTC) | встановлюється при створенні |

### 4.10 Order (розширення)

| Поле | Тип | Обмеження |
|---|---|---|
| `Id` | `OrderId` | PK |
| `UserId` | `UserId` | FK → `users`, restrict |
| `Status` | `OrderStatus` | `Created` / `Cancelled`, зберігається рядком |
| `CreatedAt` | `DateTime` (UTC) | встановлюється при створенні |
| `UpdatedAt` | `DateTime?` (UTC) | заповнюється в `Cancel()` |
| `Items` | `ICollection<OrderItem>` | one-to-many, cascade |
| `TotalPrice` | `decimal` | обчислюється з позицій, у БД не зберігається |

### 4.11 OrderItem (розширення)

| Поле | Тип | Обмеження |
|---|---|---|
| `Id` | `OrderItemId` | PK |
| `OrderId` | `OrderId` | FK → `orders`, cascade |
| `ProductId` | `ProductId?` | FK → `products`, set null |
| `ProductTitle` | `string` | назва товару на момент покупки |
| `UnitPrice` | `decimal` | ціна товару на момент покупки, `numeric(10,2)` |
| `Quantity` | `int` | 1–100; у БД check-обмеження `ck_order_items_quantity` |

Позиція зберігає знімок назви й ціни, тому зміна ціни чи видалення товару вже оформлене замовлення не змінює: після видалення товару `productId` позиції стає `null`.

---

## 5. API — ендпоінти

Обов'язкові ендпоінти з вимог позначено як **Основа**; додані нами — як **Розширення**.

### Категорії

| # | Метод і маршрут | Тип | Поведінка | Коди |
|---|---|---|---|---|
| 1 | `POST /categories` | Основа | Створити категорію. Лише Admin. | 201, 400, 401, 403, 409 (назва зайнята) |
| 2 | `GET /categories/{id}` | Основа | Категорія за id | 200, 404 |
| 3 | `GET /categories` | Розширення | Список категорій, сортування за `name` asc | 200 |
| 13 | `PUT /categories` | Розширення | Перейменувати категорію; id у тілі запиту; власна назва не вважається конфліктом. Лише Admin. | 200, 400, 401, 403, 404, 409 |

### Товари

| # | Метод і маршрут | Тип | Поведінка | Коди |
|---|---|---|---|---|
| 4 | `GET /products` | Основа | Список товарів разом із категоріями; сортування за `createdAt` desc, без пагінації | 200 |
| 5 | `POST /products` | Основа | Створити товар із `price`, `stockQuantity`, списком `categoryIds` і необов'язковими `specs`; після успіху надіслати сповіщення через `INotificationService`. Лише Admin. | 201, 400, 401, 403, 404 (перелік відсутніх id категорій), 409 (назва зайнята) |
| 6 | `PUT /products` | Основа | Повністю замінити `title`, `description`, `price`, `stockQuantity`, `categoryIds` і `specs` товару з тіла запиту та пересинхронізувати категорії (додати нові, прибрати зняті). Уся операція — в одній транзакції. Лише Admin. | 200, 400, 401, 403, 404 (товар або категорію не знайдено), 409 (назва зайнята іншим товаром) |
| 7 | `DELETE /products/{id}` | Основа | Видалити товар; зв'язки, записи зображень і відгуки — каскадно в БД, далі best-effort прибирання теки зображень (розд. 7.5). Лише Admin. | 204, 401, 403, 404 |
| 8 | `GET /products/{id}` | Розширення | Деталі товару (категорії, specs, зображення, `stockQuantity`, `reviewsCount`, `averageRating`) | 200, 404 |
| 14 | `POST /products/filter` | Розширення | Фільтрація за `title`, `description`, `brand`, `model`, `color`, `condition`, `manufactureYearFrom/To`, `createdAtFrom/To`; усі параметри необов'язкові, комбінуються через «І» | 200 (порожній список, якщо збігів немає) |

> **Про `PUT /products`.** За вимогами маршрут оновлення — `PUT /{items}`, тобто без id у шляху; ідентифікатор товару передається в тілі запиту. Саме в такому вигляді ендпоінт і реалізується.
>
> `PUT` замінює ресурс повністю, часткових оновлень (`PATCH`) немає: `categoryIds` обов'язковий і не порожній, відсутній `specs` означає `ProductSpecs.Empty()`. Категорії товару після операції дорівнюють рівно тому набору, що прийшов у тілі.

### Зображення

| # | Метод і маршрут | Тип | Поведінка | Коди |
|---|---|---|---|---|
| 9 | `POST /products/{id}/images` | Основа | Завантажити файл (`multipart/form-data`): спершу запис `ProductImage`, потім збереження через `IFileStorage` за шляхом `{productId}/{imageId}{extension}`. Лише Admin. | 201, 400, 401, 403, 404 |
| 10 | `GET /products/{id}/images` | Розширення | Список зображень товару; сортування за `sortOrder`, потім `createdAt` | 200, 404 |
| 11 | `DELETE /products/{id}/images/{imageId}` | Розширення | Видалити зображення (БД + файл). Лише Admin. | 204, 401, 403, 404 |
| 12 | `GET /products/{id}/images/{imageId}` | Розширення | Віддати байти зображення з правильним `Content-Type` | 200, 404 |

> **Про 404 у #11 і #12.** `404` віддається і коли немає товару, і коли немає зображення — зокрема коли `imageId` існує, але належить **іншому** товару. Зображення завжди шукається за парою `{productId, imageId}` (розд. 7.5).

### Відгуки

| # | Метод і маршрут | Тип | Поведінка | Коди |
|---|---|---|---|---|
| 15 | `POST /products/{id}/reviews` | Розширення | Залишити відгук; один автор — один відгук на товар. Потрібен логін. | 201, 400, 401, 404, 409 (автор уже залишив відгук) |
| 16 | `GET /products/{id}/reviews` | Розширення | Відгуки товару; сортування за `createdAt` desc | 200, 404 |
| 17 | `GET /products/{id}/reviews/{reviewId}` | Розширення | Відгук за id | 200, 404 |
| 18 | `PUT /products/{id}/reviews` | Розширення | Змінити `rating` і `comment`; id відгуку в тілі, як у `PUT /products`. Потрібен логін. | 200, 400, 401, 404 |
| 19 | `DELETE /products/{id}/reviews/{reviewId}` | Розширення | Видалити відгук. Потрібен логін. | 204, 401, 404 |

> Відгук, як і зображення, шукається за парою `{productId, reviewId}`: `reviewId` чужого товару дає `404`. `averageRating` у деталях товару округлюється до одного знака; без відгуків — `null`.

### Покупці

| # | Метод і маршрут | Тип | Поведінка | Коди |
|---|---|---|---|---|
| 20 | `POST /users` | Розширення | Зареєструвати покупця (`RegisterUserCommand`): email нормалізується, пароль хешується | 201, 400, 409 (email зайнятий) |
| 21 | `GET /users/{id}` | Розширення | Покупець за id, без пароля; тільки сам користувач або Admin | 200, 403, 404 |
| 26 | `POST /auth/register` | Розширення | Те саме, що `POST /users`, для auth-клієнтів | 201, 400, 409 |
| 27 | `POST /auth/login` | Розширення | Логін, повертає JWT | 200, 400, 401 |
| 28 | `GET /users/me` | Розширення | Поточний користувач за JWT, без пароля | 200, 401, 404 |

### Замовлення

| # | Метод і маршрут | Тип | Поведінка | Коди |
|---|---|---|---|---|
| 22 | `POST /orders` | Розширення | Оформити замовлення: список `{productId, quantity}`; `userId` необов'язковий — для покупця береться з JWT, Admin може вказати явно; у транзакції атомарно списує залишок | 201, 400, 401, 403, 404 (покупця не знайдено або перелік відсутніх id товарів), 409 (недостатньо на складі, поле `insufficientStockProductIds`) |
| 23 | `GET /orders/{id}` | Розширення | Замовлення з позиціями й `totalPrice`; тільки своє або Admin | 200, 403, 404 |
| 24 | `GET /users/{id}/orders` | Розширення | Замовлення покупця; тільки сам або Admin | 200, 403, 404 |
| 25 | `POST /orders/{id}/cancel` | Розширення | Скасувати своє замовлення; тільки своє або Admin; залишок повертається на склад | 200, 403, 404, 409 (уже скасоване) |
| 29 | `GET /orders` | Розширення | Усі замовлення з фільтрами `status` і `userId`; сортування за `createdAt` desc. Лише Admin | 200, 400, 401, 403 |

### Формат DTO

Доменні сутності напряму не серіалізуються; назви полів — camelCase.

| DTO | Поля |
|---|---|
| `CategoryDto` | `id`, `name`, `createdAt` |
| `ProductListItemDto` | `id`, `title`, `description`, `price`, `stockQuantity`, `createdAt`, `updatedAt`, `specs`, `categories` — без `images` |
| `ProductDetailsDto` | те саме + `images`, `reviewsCount`, `averageRating` |
| `ProductImageDto` | `id`, `originalName`, `contentType`, `sizeBytes`, `sortOrder`, `imageUrl` |
| `ProductReviewDto` | `id`, `productId`, `authorName`, `rating`, `comment`, `createdAt`, `updatedAt` |
| `CreateProductReviewDto` | `authorName`, `rating`, `comment` |
| `UpdateProductReviewDto` | `id`, `rating`, `comment` |
| `CreateCategoryDto` | `name` |
| `UpdateCategoryDto` | `id`, `name` |
| `CreateProductDto` | `title`, `description`, `price`, `stockQuantity`, `categoryIds`, `specs?` |
| `UpdateProductDto` | `id`, `title`, `description`, `price`, `stockQuantity`, `categoryIds`, `specs?` |
| `UserDto` | `id`, `email`, `displayName`, `role`, `createdAt` — без `passwordHash` |
| `CreateUserDto` | `email`, `password`, `displayName` |
| `LoginUserDto` | `email`, `password` |
| `AuthTokenDto` | `token`, `expiresAt` |
| `OrderDto` | `id`, `userId`, `status`, `totalPrice`, `createdAt`, `updatedAt`, `items` |
| `OrderItemDto` | `id`, `productId?`, `productTitle`, `unitPrice`, `quantity`, `lineTotal` |
| `CreateOrderDto` | `userId?` (для покупця ігнорується/береться з JWT), `items` (`CreateOrderItemDto`: `productId`, `quantity`) |
| `ProductFilterDto` | `title?`, `description?`, `brand?`, `model?`, `color?`, `condition?`, `manufactureYearFrom?`, `manufactureYearTo?`, `createdAtFrom?`, `createdAtTo?` |

`categories` у відповідях товару — це `CategoryDto` (id і назва), а не елементи link-таблиці.

Приклад фільтра:

```http
POST /products/filter
Content-Type: application/json

{
  "brand": "fender",
  "manufactureYearFrom": 2020,
  "createdAtTo": "2026-11-28T00:00:00Z"
}
```

### Приклади запитів і відповідей

`POST /products`
```json
{
  "title": "Fender Stratocaster Player",
  "description": "Електрогітара, вудкорт-корпус, 22 лади.",
  "price": 1299.99,
  "categoryIds": ["11111111-1111-1111-1111-111111111111"],
  "specs": {
    "brand": "Fender",
    "model": "Stratocaster Player",
    "color": "Sunburst",
    "condition": "New",
    "manufactureYear": 2022
  }
}
```
Відповідь `201 Created`, заголовок `Location: /products/{id}`:
```json
{
  "id": "22222222-2222-2222-2222-222222222222",
  "title": "Fender Stratocaster Player",
  "description": "Електрогітара, вудкорт-корпус, 22 лади.",
  "price": 1299.99,
  "createdAt": "2026-10-16T10:00:00Z",
  "updatedAt": null,
  "specs": { "brand": "Fender", "model": "Stratocaster Player", "color": "Sunburst", "condition": "New", "manufactureYear": 2022 },
  "categories": [ { "id": "11111111-1111-1111-1111-111111111111", "name": "Електрогітари", "createdAt": "2026-10-15T09:00:00Z" } ],
  "images": [],
  "reviewsCount": 0,
  "averageRating": null
}
```

`PUT /products` (id — у тілі, не в маршруті)
```json
{
  "id": "22222222-2222-2222-2222-222222222222",
  "title": "Fender Stratocaster Player Plus",
  "description": "Електрогітара, вудкорт-корпус, 22 лади, оновлений опис.",
  "price": 1399.00,
  "categoryIds": [
    "11111111-1111-1111-1111-111111111111",
    "55555555-5555-5555-5555-555555555555"
  ],
  "specs": {
    "brand": "Fender",
    "model": "Stratocaster Player Plus",
    "color": "Sunburst",
    "condition": "New",
    "manufactureYear": 2022
  }
}
```
Відповідь `200 OK` — той самий `ProductDetailsDto`, що й на `POST`, але з непорожнім `updatedAt` і пересинхронізованим списком `categories`:
```json
{
  "id": "22222222-2222-2222-2222-222222222222",
  "title": "Fender Stratocaster Player Plus",
  "description": "Електрогітара, вудкорт-корпус, 22 лади, оновлений опис.",
  "price": 1399.00,
  "createdAt": "2026-10-16T10:00:00Z",
  "updatedAt": "2026-10-16T12:30:00Z",
  "specs": { "brand": "Fender", "model": "Stratocaster Player Plus", "color": "Sunburst", "condition": "New", "manufactureYear": 2022 },
  "categories": [
    { "id": "11111111-1111-1111-1111-111111111111", "name": "Електрогітари", "createdAt": "2026-10-15T09:00:00Z" },
    { "id": "55555555-5555-5555-5555-555555555555", "name": "Fender", "createdAt": "2026-10-15T09:05:00Z" }
  ],
  "images": [],
  "reviewsCount": 0,
  "averageRating": null
}
```

`POST /products/{id}/reviews`
```json
{
  "authorName": "Oleksandr",
  "rating": 5,
  "comment": "Чудовий тон і сустейн"
}
```
Відповідь `201 Created`, заголовок `Location: /products/{id}/reviews/{reviewId}`:
```json
{
  "id": "66666666-6666-6666-6666-666666666666",
  "productId": "22222222-2222-2222-2222-222222222222",
  "authorName": "Oleksandr",
  "rating": 5,
  "comment": "Чудовий тон і сустейн",
  "createdAt": "2026-12-01T10:00:00Z",
  "updatedAt": null
}
```

Приклад відповіді `404`, коли вказано неіснуючі категорії:
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "One or more categories were not found",
  "status": 404,
  "missingCategoryIds": ["33333333-3333-3333-3333-333333333333"]
}
```

---

## 6. Правила валідації

| Поле | Правила |
|---|---|
| `Category.Name` | обов'язкове, максимум 255 символів, унікальне |
| `Product.Title` | обов'язкове, 3–255 символів, унікальне |
| `Product.Description` | обов'язкове, 3–500 символів |
| `Product.Price` | більше 0, не більше 1 000 000, не більше двох знаків після коми |
| `Product.StockQuantity` | ціле від 0 до 100 000 |
| `Product.CategoryIds` | обов'язкове, не порожнє; усі id існують (і в `POST`, і в `PUT`) |
| `User.Email` | обов'язкове, коректний email, до 255 символів, унікальне без урахування регістру |
| `User.Password` | обов'язкове, 8–100 символів |
| `User.DisplayName` | обов'язкове, 3–100 символів |
| `Order.Items` | не порожній список; кожен товар — не більше одного разу; `quantity` 1–100; усі товари існують; на складі достатньо (інакше 409) |
| `ProductReview.AuthorName` | обов'язкове, 2–100 символів, унікальне в межах товару |
| `ProductReview.Rating` | ціле від 1 до 5 |
| `ProductReview.Comment` | обов'язкове, 3–1000 символів |
| Будь-який id у маршруті чи тілі | не `Guid.Empty` |
| Файл зображення | обов'язковий, не порожній; ≤ 5 МБ; реальний тип `image/jpeg`, `image/png` або `image/webp` |

- Унікальність перевіряється в command handler і повертається як `AlreadyExists` → `409`.
- Усі помилки валідації повертаються як `400` з тілом `ValidationProblemDetails`:
  - валідація DTO/команди — FluentValidation у MediatR-пайплайні;
  - перевірки файлу зображення (порожній, завеликий, тип не з білого списку) — `ProductImageInvalidFileException` з полем `File`;
  - порожній id у маршруті (зокрема в `GET`, де команди немає) — `EmptyRouteIdFilter` з назвою параметра маршруту як ключем.
- Фільтр не є командою запису: невалідні типи в тілі запиту відхиляються стандартною модельною валідацією `400`.
- Валідація **ніколи** не дає `500`.
- **Рекомендовано** (не обов'язково за вимогами): додатковий унікальний індекс у БД на `title`/`name` та обробка помилки PostgreSQL `23505`, щоб захиститись від гонки.

---

## 7. Зображення товару

### 7.1 Де фізично лежать файли

Корінь сховища береться з конфігурації (`Storage:RootPath`). Локальний дефолт — папка `storage/` у корені репозиторію, і вона **має бути** додана в `.gitignore` (див. Етап 0, розд. 13); для Docker і деплою шлях може бути зовнішнім (volume) — код від цього не залежить і працює лише з відносними шляхами.

Шлях файлу формується як `{productId}/{imageId}{extension}`:

```
storage\                 ← Storage:RootPath (дефолт; у Docker — точка монтування volume)
  {productId}\
    {imageId}.jpg
    {imageId}.png
```

Папки створює код (`Directory.CreateDirectory`) — вручну нічого не закладається. Оригінальна назва файлу на диску не використовується; вона зберігається лише в БД для показу користувачу.

`StoredExtension` береться з **реального** типу файлу, а не з імені: `image/jpeg` → `.jpg`, `image/png` → `.png`, `image/webp` → `.webp`.

### 7.2 Що зберігається в БД

`ProductImage` зберігає `Id`, `ProductId`, `OriginalName`, `StoredExtension`, `ContentType`, `SizeBytes`, `SortOrder`, `CreatedAt`.

**Повний URL у БД не зберігається.** Він обчислюється на льоту з `ProductId` та `Id` (а за потреби абсолютного посилання — ще й із базової адреси з конфігурації). Завдяки цьому зміна хоста, порту, домену чи перехід на CDN не вимагають міграцій БД.

### 7.3 Як формується посилання на зображення

- `imageUrl = /products/{productId}/images/{imageId}` — **відносний** шлях. Він збігається з маршрутом віддачі байтів (розд. 5, #12), тож клієнт може одразу його завантажити, а тести — звірити без знання хоста й порту.
- `PublicBaseUrl` зі strongly-typed settings-класу — **необов'язкова** база для побудови абсолютного посилання клієнтом (або майбутнім CDN). У `imageUrl` вона **не** входить.
- DTO зображення повертає `imageUrl` разом із метаданими, тож клієнту не треба знати внутрішню структуру сховища.

### 7.4 Як це виглядає в запитах

**Завантаження** — клієнт пише лише id товару в URL і сам файл у тілі:

```
POST /products/22222222-2222-2222-2222-222222222222/images
Content-Type: multipart/form-data; boundary=----X

------X
Content-Disposition: form-data; name="file"; filename="strat.jpg"
Content-Type: image/jpeg

<бінарні дані файлу>
------X--
```

Клієнт не знає ні шляху, ні `imageId`, ні розширення — усе генерує сервер. Відповідь `201 Created`:

```json
{
  "id": "44444444-4444-4444-4444-444444444444",
  "originalName": "strat.jpg",
  "contentType": "image/jpeg",
  "sizeBytes": 245120,
  "sortOrder": 0,
  "imageUrl": "/products/22222222-2222-2222-2222-222222222222/images/44444444-4444-4444-4444-444444444444"
}
```

**Читання** — клієнт іде за отриманим `imageUrl`:

```
GET /products/22222222-2222-2222-2222-222222222222/images/44444444-4444-4444-4444-444444444444
→ 200, Content-Type: image/jpeg, <байти файлу>
```

Повний ланцюжок:

```
клієнт: POST /products/{productId}/images + файл
   ↓
сервер: imageId = Guid.New() → запис у БД → файл у сховищі за шляхом {productId}/{imageId}{ext}
   ↓
клієнт: GET /products/{productId} → отримує images[].imageUrl
   ↓
клієнт: GET imageUrl → отримує самі байти картинки
```

### 7.5 Правила та обмеження

- `IFileStorage`: `SaveAsync(relativePath, stream, ct)`, `OpenReadAsync(relativePath, ct)`, `DeleteAsync(relativePath, ct)`, `DeleteDirectoryAsync(relativePath, ct)`. Усі шляхи — відносні до `Storage:RootPath`.
- Порядок у handler: спершу створити запис `ProductImage` і зберегти зміни, потім записати файл; при помилці запису — прибрати запис (компенсація).
- Обмеження: розмір ≤ 5 МБ, білий список типів (jpeg/png/webp), **перевірка реального типу за сигнатурою (magic bytes)**, без сторонніх бібліотек:
  - JPEG — `FF D8 FF`;
  - PNG — `89 50 4E 47 0D 0A 1A 0A`;
  - WebP — `52 49 46 46` (`RIFF`) на початку і `57 45 42 50` (`WEBP`) за зміщенням 8.
  Ні `Content-Type` із запиту, ні розширення з `filename` не вважаються доказом типу.
- `SortOrder` при завантаженні = `max(існуючих SortOrder) + 1` для цього товару; перший файл отримує `0`.
- Зображення завжди шукається за **парою** `{productId, imageId}`. Отримання чи видалення за одним `imageId` (без прив'язки до товару з маршруту) заборонене.
- `OriginalName` санітизується і ніколи не використовується як шлях на диску.
- Захист від path traversal: шлях складається лише з `Guid`-ів, і перевіряється, що результат лежить усередині кореня сховища.
- Зображення незмінні (шлях містить `imageId`), тож віддаються з довгим `Cache-Control` та `ETag`.
- Видалення товару (`DELETE /products/{id}`, #7): БД чиститься каскадом, і додатково **best-effort** прибирається тека `{productId}`. Якщо прибирання файлів не вдалося — пишемо попередження в лог і все одно віддаємо `204`: джерело істини — БД, а не диск. Окремого ендпоінта чи фонової задачі для збирання сиріт на цьому етапі немає.
- Docker: папку сховища монтуємо як volume, інакше файли зникають при перезапуску контейнера.
- Тести: `IFileStorage` підмінюється дублікатом або використовує тимчасову папку; обов'язковий сценарій перевіряє запис у БД, а не наявність файлу.

---

## 8. Помилки та відображення на HTTP

Функціональний стиль будується на **`LanguageExt.Core`** (власні `Result`/`Maybe` заборонені).

- Пошук однієї сутності повертає `Option<T>`; перевірки `== null` / `!= null` у handler'ах не використовуються.
- Command handler повертає `Either<TError, TResult>`: `Left` — бізнес-помилка, `Right` — успіх.
- Бізнес-помилки не кидаються; виняток з інфраструктури загортається в `Unhandled(exception)`.
- Потік handler'а будується комбінаторами `Match`/`MatchAsync`, `Bind`/`BindAsync`, `Map`/`MapAsync`.
- Оновлення товару виконується в транзакції: `commit` при `Right`, `rollback` при `Left` або винятку. Межа транзакції живе в **Application**: handler дістає її через `IUnitOfWork` (розд. 10) і сам вирішує, коли commit, а коли rollback. EF-типів в Application немає.

**Ієрархії помилок** — абстрактна база на кожну сутність плюс конкретні класи-нащадки; **їх не кидають, а повертають як значення**:

| Сутність | База | Класи-нащадки |
|---|---|---|
| Category | `CategoryException(CategoryId id, string message, Exception? inner = null)` | `CategoryAlreadyExistsException`, `CategoryNotFoundException`, `CategoryUnhandledException` |
| Product | `ProductException(ProductId id, string message, Exception? inner = null)` | `ProductAlreadyExistsException`, `ProductNotFoundException`, `ProductCategoriesNotFoundException` (несе `IReadOnlyList<CategoryId> MissingCategoryIds`), `ProductUnhandledException` |
| ProductImage | `ProductImageException(ProductImageId id, string message, Exception? inner = null)` | `ProductImageNotFoundException`, `ProductImageOwnerNotFoundException` (товар із маршруту не знайдено), `ProductImageInvalidFileException`, `ProductImageUnhandledException` |
| ProductReview | `ProductReviewException(ProductReviewId id, string message, Exception? inner = null)` | `ProductReviewAlreadyExistsException`, `ProductReviewNotFoundException`, `ProductReviewOwnerNotFoundException` (товар із маршруту не знайдено), `ProductReviewUnhandledException` |
| User | `UserException(UserId id, string message, Exception? inner = null)` | `UserAlreadyExistsException`, `UserNotFoundException`, `InvalidCredentialsException` (для майбутнього логіну), `UserUnhandledException` |
| Order | `OrderException(OrderId id, string message, Exception? inner = null)` | `OrderNotFoundException`, `OrderUserNotFoundException`, `OrderProductsNotFoundException` (несе `IReadOnlyList<ProductId> MissingProductIds`), `OrderInsufficientStockException` (несе `IReadOnlyList<ProductId> ProductIds`), `OrderAlreadyCancelledException`, `OrderUnhandledException` |

Коли сутності ще не існує (напр. помилка під час створення), базовий клас приймає `CategoryId.Empty()` / `ProductId.Empty()` / `ProductImageId.Empty()` / `ProductReviewId.Empty()` / `UserId.Empty()` / `OrderId.Empty()` — саме для цього існують фабрики `Empty()`.

**Мапінг у HTTP** відбувається в одному місці — фабрика `ToObjectResult(this <Entity>Exception error)` зі `switch` на всі класи-нащадки. Гілка `_ =>` кидає `NotImplementedException`, щоб новий клас помилки не «провалився» тихо в код за замовчуванням:

| Помилка | HTTP |
|---|---|
| `CategoryAlreadyExistsException`, `ProductAlreadyExistsException`, `ProductReviewAlreadyExistsException`, `UserAlreadyExistsException`, `OrderAlreadyCancelledException`, `OrderInsufficientStockException` (поле `insufficientStockProductIds`) | 409 Conflict |
| `CategoryNotFoundException`, `ProductNotFoundException`, `ProductCategoriesNotFoundException` | 404 Not Found |
| `ProductImageNotFoundException`, `ProductImageOwnerNotFoundException` | 404 Not Found |
| `ProductReviewNotFoundException`, `ProductReviewOwnerNotFoundException` | 404 Not Found |
| `UserNotFoundException`, `OrderNotFoundException`, `OrderUserNotFoundException`, `OrderProductsNotFoundException` (поле `missingProductIds`) | 404 Not Found |
| `InvalidCredentialsException` | 401 Unauthorized |
| `ProductImageInvalidFileException` | 400 Bad Request (`ValidationProblemDetails`, поле `File`) |
| `CategoryUnhandledException`, `ProductUnhandledException`, `ProductImageUnhandledException`, `ProductReviewUnhandledException`, `UserUnhandledException`, `OrderUnhandledException` (деталі — лише в Development) | 500 Internal Server Error |
| Помилка валідації DTO/команди/файлу | 400 Bad Request (`ValidationProblemDetails`) |

`ProductImageNotFoundException`, `ProductImageOwnerNotFoundException` і випадок «`imageId` належить іншому товару» дають однаковий `404`, щоб контракт залишався єдиним; різниця — лише в `title` тіла `ProblemDetails`.

Усі відповіді з помилками — у форматі `ProblemDetails`, тож контракт помилок єдиний для всіх кодів.

---

## 9. Архітектура та стек

### 9.1 Структура рішення

```
src/
  Domain/          сутності, strongly-typed ids, value objects
  Application/     команди, handlers, validators, pipeline behaviours, інтерфейси, помилки
  Infrastructure/  DbContext, конфігурації, міграції, репозиторії, зовнішні сервіси
  Api/             контролери, DTO, фільтри, мапінг помилок, composition root
tests/
  Api.Tests.Integration/
  Tests.Common/    WebApplicationFactory, базовий клас, test doubles
  Tests.Data/      фабрики тестових даних
```

**Правила залежностей:**

- `Domain` — ні від чого не залежить і не містить інфраструктурних пакетів.
- `Application` → `Domain`.
- `Infrastructure` → `Application`, `Domain`.
- `Api` → `Application`, `Infrastructure`.

Кожен шар має власний DI-метод, який викликає `Program.cs`: `AddApplicationServices()` у `Application/ConfigureApplicationServices.cs`, `AddInfrastructureServices(configuration)` у `Infrastructure/ConfigureInfrastructureServices.cs`, а робота з персистентністю — у `Infrastructure/Persistence/ConfigurePersistenceServices.cs` з приватним `AddRepositories`. Реєстрація контролерів і CORS — в `Api/Modules/SetupModule.cs`.

### 9.2 Технології

| Область | Пакет | Версія |
|---|---|---|
| Runtime | .NET | 10.0 |
| Web | ASP.NET Core (controllers, не Minimal API) | — |
| CQRS / Mediator | MediatR | 12.5.0 |
| Валідація | FluentValidation + FluentValidation.DependencyInjectionExtensions | 12.2.0 |
| Функціональні типи | LanguageExt.Core | 4.4.9 |
| ORM / БД | Microsoft.EntityFrameworkCore (+ `.Design` для міграцій) | 10.0.13 |
| Провайдер БД | Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.3 |
| Іменування | EFCore.NamingConventions (snake_case) | 10.0.1 |
| Документація (UI) | Swashbuckle.AspNetCore (Swagger UI на `/swagger`, лише Development) | 10.2.3 |
| Фреймворк тестів | xunit / xunit.runner.visualstudio / Microsoft.NET.Test.Sdk / coverlet.collector | 2.9.3 / 3.1.4 / 17.14.1 / 6.0.4 |
| Тестовий хост | Microsoft.AspNetCore.Mvc.Testing | 10.0.13 |
| Контейнери в тестах | Testcontainers.PostgreSql | 4.16.0 |
| Асерції | FluentAssertions | 7.2.2 |
| DI | Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.13 |

**Про версії, важливо для відтворюваності:**

- Кожен пакет пишеться з **точною** версією у `.csproj` (`Version="12.5.0"`). Діапазони, `*` і floating-версії заборонені.
- MediatR — **12.5.0**, остання безкоштовна (на nuget.org актуальна 14.2.0, але 13+ потребує ліцензійного ключа, тому не оновлюємо).
- FluentAssertions — **7.2.2** (безкоштовна; актуальна 8.11.0 — комерційна). Як альтернатива — Shouldly 4.x; обираємо одну бібліотеку.
- LanguageExt.Core — **4.4.9**, і це наразі актуальна стабільна версія; лінійка 5.x стабільною не вийшла — не беремо.
- Версії з таблиці вище **звірено з nuget.org і перевірено `dotnet restore` на `net10.0`** (16.10.2026) — повний набір резолвиться без конфліктів.
- Документація — **Swagger UI** (`Swashbuckle.AspNetCore`): `AddEndpointsApiExplorer()` + `AddSwaggerGen()`, а `AddOpenApi()`/`MapOpenApi()` у `Program.cs` прибираються. Пакет `Microsoft.AspNetCore.OpenApi` у проєкті не використовується.

---

## 10. Вимоги до шарів

### Domain

- Приватні конструктори та фабричні методи; приватні сетери; поведінкові методи; UTC.
- `ProductSpecs` — незмінний record із nullable-властивостями та фабрикою `Empty()`.

### Application

- Кожна операція запису — MediatR-команда з власним handler'ом і валідатором.
- `ValidationBehaviour<TRequest, TResponse>` запускає валідатори автоматично через `IPipelineBehavior`.
- Репозиторії для запису (`IProductRepository`, `ICategoryRepository`) і окремі query-інтерфейси для читання (`IProductQueries`, `ICategoryQueries`). В Infrastructure один клас може реалізовувати і repository, і query-інтерфейс (наприклад, `ProductRepository : IProductRepository, IProductQueries`).
- `IUnitOfWork` — межа транзакції для `UpdateProduct`, щоб `commit`/`rollback` мали власника, а Application лишався без EF:

```csharp
public interface IUnitOfWork
{
    Task<ITransactionScope> BeginTransactionAsync(CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}

public interface ITransactionScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
    Task RollbackAsync(CancellationToken ct);
}
```

- Зовнішні сервіси за інтерфейсами: `INotificationService` (після створення товару), `IFileStorage` (зображення). Заглушки в Infrastructure допустимі.
- Мапінг помилок на HTTP і DTO — не тут, а в Api.

### Infrastructure

- DbContext — `ApplicationDbContext`; `IEntityTypeConfiguration<T>` на кожну сутність (`<Entity>Configuration`), `ApplyConfigurationsFromAssembly`.
- snake_case для таблиць і колонок.
- Value converters для всіх strongly-typed ids (`HasConversion(x => x.Value, x => new ProductId(x))`) і `DateTimeUtcConverter`, що гарантує зберігання/читання `DateTime` як UTC.
- `ProductSpecs` → `OwnsOne(...).ToJson(...)` у jsonb; у `ConfigurePersistenceServices` для цього вмикається `NpgsqlDataSourceBuilder.EnableDynamicJson()` — без нього jsonb-колонка не працює.
- `ConfigurePersistenceServices` також задає `MigrationsAssembly`, `UseSnakeCaseNamingConvention()` і `ConfigureWarnings`, що ігнорує `ManyServiceProvidersCreatedWarning` і `PendingModelChangesWarning`.
- Поведінка видалення: `ProductCategory → Product` cascade; `ProductCategory → Category` restrict; `ProductImage → Product` cascade; `ProductReview → Product` cascade; `Order → User` restrict; `OrderItem → Order` cascade; `OrderItem → Product` set null.
- Склад: check-обмеження `ck_products_stock_quantity` (`stock_quantity >= 0`). Резервування — атомарний `ExecuteUpdate` з умовою `stock_quantity >= quantity` у транзакції замовлення; товари обробляються в порядку id, щоб уникнути взаємних блокувань.
- `IUnitOfWork` — реалізація поверх `IDbContextTransaction` (`BeginTransactionAsync` → `CommitAsync`/`RollbackAsync`), тип транзакції назовні не протікає.
- `IFileStorage` — `LocalFileStorage`: корінь зі `Storage:RootPath`, лише відносні шляхи, `Directory.CreateDirectory` перед записом і перевірка, що фінальний абсолютний шлях лежить усередині кореня.
- Міграції закомічені (створюються з `--output-dir Persistence/Migrations`) і застосовуються автоматично при старті застосунку — через `ApplicationDbContextInitialiser` і `Api/Modules/DbModule.cs` (`await app.InitialiseDatabaseAsync()`).
- Connection string читається з конфігурації, ключ `ConnectionStrings:DefaultConnection`.

### Api

- Запис — через `ISender`; читання — через query-інтерфейси (напряму або через тонкий сервіс рівня API).
- DTO — `record` з явними `FromDomainModel` / `ToDomainModel`; доменні сутності напряму не серіалізуються; склад DTO зафіксовано в розд. 5.
- `201 Created` із заголовком `Location` і тілом створеного DTO.
- Налаштування прив'язані до strongly-typed settings-класу (`ConnectionStrings`, `Storage:RootPath`, `PublicBaseUrl`); контролери й CORS реєструються в `Api/Modules/SetupModule.cs`.
- `ValidationExceptionFilter` у `Api/Modules/Errors/` перетворює `ValidationException` на `ValidationProblemDetails` зі статусом 400 і підключається до контролерів через `options.Filters.Add<ValidationExceptionFilter>()`.
- `EmptyRouteIdFilter` там же відхиляє `Guid.Empty` у параметрах маршруту ще до виклику дії: `400` з `ValidationProblemDetails`.
- Авторизація: JWT Bearer; політика `AdminOnly` (`RequireRole("Admin")`) на змінах каталогу й `GET /orders`; зміни відгуків — `[Authorize]`; у Swagger є кнопка **Authorize**.
- `AdminSeeder` у Development створює адміна з секції `Admin` (`admin@niko.local` / `Admin12345`, лише локальний дефолт), якщо такого email ще немає; пароль хешується.
- `public partial class Program { }` для тестового проєкту.

---

## 11. Тестування

### Інфраструктура тестів

- `IntegrationTestWebFactory` успадковує `WebApplicationFactory<Program>`, піднімає PostgreSQL у Testcontainers, підключає `appsettings.Test.json`, повторює Npgsql/snake_case/migrations-налаштування та замінює `INotificationService` in-memory дублікатом.
- `BaseIntegrationTest` дає готові `HttpClient` (без автоматичного redirect) і `ApplicationDbContext` для підготовки даних та перевірок.
- Тестова автентифікація: `TestAuthHandler` з роллю `Admin` і схемою `TestScheme`; для клієнтських сценаріїв використовується реальний JWT.
- Дані — з фабрик у `Tests.Data` (`CategoriesTestData`, `ProductsTestData`, `ProductImagesTestData`, `ProductReviewsTestData`, `UsersTestData`, `OrdersTestData`); тестові класи сідають їх у `InitializeAsync` і прибирають у `DisposeAsync`.
- `dotnet test` проходить на чистій машині лише з .NET SDK і Docker, без локальної БД.
- Зараз у наборі **153 тестові випадки**: CRUD, фільтрація, зображення, відгуки, покупці, JWT-авторизація, адмін-доступ, склад, замовлення, контракт помилок.

### Обов'язкові сценарії

| Сутність | Сценарій | Очікування |
|---|---|---|
| Category | Створення | 201, рядок є в БД |
| Category | Дублікат назви | 409 |
| Category | Невалідні дані | 400 |
| Category | Отримання наявної | 200, коректні дані |
| Category | Отримання невідомої | 404 |
| Product | Список | 200, категорії включено |
| Product | Створення | 201, товар, зв'язки та specs у БД; сповіщення надіслано |
| Product | Невідома категорія | 404 |
| Product | Дублікат назви | 409 |
| Product | Невалідні дані | 400 |
| Product | Оновлення | 200, нові значення в БД, категорії пересинхронізовано |
| Product | Оновлення з невідомою категорією | 404 |
| Product | Оновлення невідомого товару | 404 |
| Product | Видалення | 204, товар, зв'язки й зображення видалено |
| Product | Видалення невідомого | 404 |
| ProductImage | Завантаження до наявного товару | 201, запис у БД |
| ProductImage | Завантаження до невідомого товару | 404 |
| ProductImage | Віддача байтів | 200, правильний `Content-Type`, байти збігаються |
| ProductImage | Видалення | 204, запис у БД зник |
| ProductImage | `imageId` існує, але належить іншому товару | 404 |
| ProductImage | Підроблений тип (розширення `.png`, вміст не PNG) | 400 |

**Додатково (наші розширення):** порожній каталог → `200 []`; сповіщення не надсилається при помилці; завеликий файл → `400`; невірний тип файлу → `400`; видалення товару з зображеннями прибирає теку сховища.

### Фільтрація товарів

`POST /products/filter` приймає `ProductFilterDto`, усі поля якого nullable. Перевіряються:

- `title`, `description`, `brand`, `model`, `color`, `condition` — частковий збіг без урахування регістру;
- `manufactureYearFrom/To` — діапазон включно;
- `createdAtFrom/To` — діапазон включно, дати інтерпретуються як UTC.

Окремі тести покривають кожен параметр, регістронезалежність, включні межі, обидві межі, комбінацію параметрів, порожній фільтр і фільтр без збігів.

### Відгуки

`ProductReviewsControllerTests` (19 тестових випадків) перевіряють: створення (201, запис у БД, `Location`); той самий автор для іншого товару — 201; повторний відгук автора — 409; невідомий товар — 404; рейтинг 0 і 6 та порожні поля — 400; список відгуків від нових до старих; відгук за id; `reviewId` чужого товару — 404 для читання й видалення; оновлення (`updatedAt` заповнено, автор не змінився); оновлення невідомого відгуку — 404; невалідне оновлення — 400; видалення — 204; каскадне видалення відгуків разом із товаром; `reviewsCount` і `averageRating` у деталях товару, зокрема `null` без відгуків.

### Ціна, покупці й замовлення

- `ProductsControllerTests`: ціна зберігається при створенні й оновленні; ціна 0, від'ємна, більша за 1 000 000 або з трьома знаками після коми — 400.
- `UsersControllerTests` (5): реєстрація (201, email у нижньому регістрі, у БД лише хеш, у відповіді немає пароля); дубль email без урахування регістру — 409; невалідні дані — 400; покупець за id — 200; невідомий — 404.
- Тести Миколи для `User`: хешування пароля, `RegisterUserCommand`, збереження й унікальність email у БД.
- `OrdersControllerTests` (16): створення (201, позиції, ціни й `totalPrice`); невідомий покупець або товар — 404 з переліком відсутніх id; порожній список, `quantity` 0 і 101, дубль товару — 400; замовлення за id; замовлення покупця від нових до старих; невідомі замовлення й покупець — 404; скасування — 200, повторне — 409; зміна ціни й видалення товару не змінюють уже оформлене замовлення.

### Адмін, доступ і склад

- `CatalogAccessTests` (12): без токена зміни каталогу — 401; Customer на `POST`/`PUT`/`DELETE` товарів, категорій і зображень — 403; Admin зі справжнім JWT створює товар — 201; читання каталогу без токена — 200; відгук без токена — 401, покупцем — 201.
- `AdminOrdersTests` (13): `GET /orders` для Admin — усі замовлення від нових до старих, фільтри `status` і `userId`, невідомий статус — 400; Customer — 403, без токена — 401; Admin читає й скасовує чужі замовлення, створює замовлення для будь-якого покупця; Customer чужі — 403.
- `AdminSeederTests` (4): адмін створюється один раз, пароль зберігається хешем, без налаштувань seed пропускається, створений адмін логіниться й має роль Admin.
- `OrderStockTests` (5): замовлення списує залишок; нестача — 409 і жодних змін; скасування повертає залишок, повторне — ні; з 5 паралельних замовлень останньої одиниці проходить рівно одне.

---

## 12. Результати та критерії приймання

1. Git-репозиторій зі змістовною інкрементною історією комітів — не один «initial commit» і без повідомлень типу «fix» чи «update».
2. `README.md`: тема й мапінг ролей (розділ 3), запуск API (Docker + `dotnet run`), запуск тестів, примітка про зафіксовані версії.
3. Закомічені міграції EF Core.
4. Жодних реальних секретів — лише локальні дефолти.
5. Усі обов'язкові ендпоінти (розділ 5) і тестові сценарії (розділ 11) працюють, `dotnet test` зелений.
6. **Додатково:** `docker-compose.yml` (API + PostgreSQL) підіймає застосунок однією командою; за наявності часу — CI на `dotnet test`.

### Стан виконання на 04.12.2026

| # | Критерій | Стан | Коментар |
|---|---|---|---|
| 1 | Інкрементна історія комітів | ✅ Виконано | Понад 40 атомарних комітів; історичні `264ec21 fix` і `dacae99 update технічне завдання` лишилися в минулому — історію не переписували |
| 2 | `README.md` | ✅ Виконано | Мапінг ролей, запуск API (Docker + `dotnet run`), запуск тестів, структура, зафіксовані версії |
| 3 | Закомічені міграції EF Core | ✅ Виконано | `InitialSchema`, `AddProductReviews`, `AddUsers`, `AddProductPrice`, `AddOrders`, `AddProductStock` у `src/Infrastructure/Persistence/Migrations/` |
| 4 | Без реальних секретів | ✅ Виконано | Лише локальні дефолти: `postgres` / `6767`, порт 5467 |
| 5 | Ендпоінти й тестові сценарії | ✅ Виконано | 29 ендпоінтів; 153 тестові випадки, `dotnet test` зелений |
| 6a | `docker-compose` API + PostgreSQL | ✅ Виконано | `docker compose up -d --build` → API на 5050, PostgreSQL на 5467 |
| 6b | CI на `dotnet test` | ✅ Виконано | GitHub Actions: build, тести, `.trx`, перевірка pending model changes |

---

## 13. Команда та план робіт

Над проєктом працюють двоє: **Микола** і **Олександр**. Базовий принцип — спільний каркас робимо разом, далі кожен веде свій вертикальний зріз (модуль від БД до HTTP), щоб мінімізувати конфлікти в Git.

**Процес (обидва):** feature-гілки, Pull Request із рев'ю другого розробника, атомарні змістовні коміти, зелений `dotnet test` перед мержем.

### Етап 0 — каркас (разом)

- [x] Solution, 4 шари, правила залежностей.
- [x] DI-методи `AddApplicationServices()` / `AddInfrastructureServices(configuration)` у файлах `Configure*Services.cs` (розд. 9.1).
- [x] `docker-compose` з PostgreSQL, connection string, порожня міграція.
- [x] Доменні примітиви: strongly-typed ids і сутності за розд. 4.
- [x] `ProductImage` доповнити полями з розд. 4.5; додати пакети з розд. 9.2 (`Swashbuckle` лишається — це наш UI документації).
- [x] `Storage:RootPath` у конфігурації та `storage/` у `.gitignore`.
- [x] README-скелет. _(оновлено: запуск, тести, структура; див. також підсумок нижче)_
- [x] Домовленості по Git (feature-гілки, PR, взаємний review). _(фактично робота йде прямо в `main`; для курсового проєкту зафіксовано як свідомий виняток)_

### Етап 1 — Category (Микола)

- [x] Домен `Category`, конфігурація EF, унікальність.
- [x] `CreateCategory` — команда, handler, validator на `Either`.
- [x] Ендпоінти `POST /categories`, `GET /categories`, `GET /categories/{id}`.
- [x] Тести категорій. _(14 тестових випадків у `CategoriesControllerTests`)_

### Етап 2 — Product (Олександр)

- [x] Домен `Product`, `ProductSpecs`, `ProductCategory`, конфігурація EF.
- [x] `IUnitOfWork` і реалізація; `CreateProduct`, `UpdateProduct` (транзакція), `DeleteProduct`.
- [x] Ендпоінти списку, деталей і CRUD; `INotificationService` (заглушка).
- [x] Тести товарів, зокрема «сповіщення надіслано». _(14 тестових випадків у `ProductsControllerTests`)_
- [x] Фільтрація товарів: `POST /products/filter` і 16 тестових випадків у `ProductsFilterTests`.

### Етап 3 — Зображення (Олександр)

- [x] `IFileStorage` і `LocalFileStorage`, корінь сховища з конфігурації.
- [x] `UploadProductImage` з валідацією реального типу/розміру; роздача файлів; прибирання файлів при видаленні товару.
- [x] Тести зображень. _(11 тестових випадків у `ProductImagesControllerTests`)_

### Етап 4 — стабілізація (разом)

- [x] Єдиний контракт помилок, `ProblemDetails` для `500`; глобальний `GlobalExceptionHandler`.
- [x] CORS і Swagger UI лише в Development.
- [x] Фінальний README.
- [x] Прогін усього набору тестів і перевірка критеріїв приймання (розділ 12). _(58 тестових випадків, `dotnet test` зелений)_

### Етап 5 — Відгуки (Олександр)

- [x] Домен `ProductReview` і `ProductReviewId`, EF-конфігурація з check-обмеженням рейтингу й унікальним індексом `(product_id, author_name)`, міграція `AddProductReviews`.
- [x] Команди `CreateProductReview`, `UpdateProductReview`, `DeleteProductReview` з валідаторами; ієрархія `ProductReviewException`.
- [x] Ендпоінти `/products/{id}/reviews`; `reviewsCount` і `averageRating` у деталях товару.
- [x] Тести відгуків. _(19 тестових випадків у `ProductReviewsControllerTests`; разом із перевіркою порожніх id — 83)_

### Етап 6 — Покупці й замовлення (Микола, Олександр)

- [x] Домен `User`, хешування пароля, `RegisterUserCommand`, міграція `AddUsers`. _(Микола)_
- [x] Ціна товару (`Price`), міграція `AddProductPrice`. _(Олександр)_
- [x] Ендпоінти `POST /users`, `GET /users/{id}`. _(Олександр)_
- [x] Домен `Order` / `OrderItem` зі знімком назви й ціни, команди `CreateOrder` і `CancelOrder`, ендпоінти замовлень, міграція `AddOrders`. _(Олександр)_
- [x] JWT: `JwtSettings`, `JwtTokenGenerator`, `POST /auth/login`, `GET /users/me`, захист замовлень і профілю. _(Микола)_
- [x] Тести: 7 для `User` (Микола), 4 для ціни, 5 для покупців, 16 для замовлень, 4 для auth/ownership; разом 119.

### Етап 7 — Адмін і склад (Олександр)

- [x] Політика `AdminOnly` на змінах каталогу; зміни відгуків лише з логіном; Bearer у Swagger.
- [x] `AdminSeeder`: адмін у Development з налаштувань, без дублів.
- [x] `GET /orders` для Admin з фільтрами `status` і `userId`.
- [x] `Product.StockQuantity`, міграція `AddProductStock`, атомарне списання при замовленні й повернення при скасуванні.
- [x] Тести: 12 доступу до каталогу, 13 адмін-замовлень, 4 seed, 5 складу; разом 153.

> Розподіл — пропозиція; його можна міняти між етапами. Незмінним лишається взаємний code review.

### Поточний стан на 05.12.2026

**Виконано:**

- **Domain.** 8 сутностей (`Product`, `Category`, `ProductCategory`, `ProductImage`, `ProductReview`, `User`, `Order`, `OrderItem`), `ProductSpecs` (jsonb), strongly-typed ids, фабрики `New`, UTC-конвертери, `UpdateDetails` / `ReplaceCategories`.
- **Infrastructure.** `ApplicationDbContext`, 8 EF-конфігурацій, snake_case, jsonb через `EnableDynamicJson()`, каскади (`Product → ProductCategory/ProductImage/ProductReview` — `CASCADE`, `Category → ProductCategory` — `RESTRICT`), унікальні індекси на `categories.name`, `products.title` і `product_reviews (product_id, author_name)`, check-обмеження рейтингу й кількості, `Order → User` restrict, `OrderItem → Product` set null, міграції `InitialSchema`, `AddProductReviews`, `AddUsers`, `AddProductPrice`, `AddOrders`, `AddProductStock`; check-обмеження залишку й атомарне резервування.
- **Application.** Команди й handler'и для категорій, товарів, зображень, відгуків, покупців і замовлень; FluentValidation + `ValidationBehaviour`; помилки як `Either<...>`; `IUnitOfWork` / `ITransactionScope` для транзакційного `PUT /products`; `IFileStorage`; `INotificationService`.
- **Api.** 29 ендпоінтів (4 категорії, 6 товарів разом із фільтрацією, 4 зображення, 5 відгуків, 3 покупців, 2 auth, 5 замовлень), політика `AdminOnly`, seed адміна, DTO, `ValidationExceptionFilter`, мапінг помилок у `ProblemDetails`, Swagger UI лише в Development, JWT Bearer, CORS, strongly-typed налаштування з `ValidateOnStart()`.
- **Зображення.** Перевірка типу за magic bytes (JPEG / PNG / WebP), ліміт 5 МБ, санітизація `OriginalName`, відносний `imageUrl`, `Cache-Control: immutable` та `ETag`, компенсація при помилці запису файлу, best-effort прибирання теки при видаленні товару.
- **Тести.** 153 тестові випадки: 21 обов'язковий сценарій розд. 11, CRUD-розширення, 16 тестів фільтрації, зображення, 19 тестів відгуків, 4 тести ціни, 12 тестів покупців, 16 тестів замовлень, 4 тести auth/ownership, 34 тести адмін-доступу, seed і складу, контракт помилок (зокрема 6 випадків порожнього id у маршруті). `IntegrationTestWebFactory` + PostgreSQL у Testcontainers, `appsettings.Test.json`, тестова автентифікація, тимчасова тека для файлів, in-memory `INotificationService`.
- **Інфраструктура.** `docker-compose.yml` з API + PostgreSQL, `Dockerfile`, healthcheck, volume для БД і сховища; README із запуском і тестами.

**Залишилося:**

- Усі обов'язкові вимоги курсового проєкту виконано.
- Технічний борг: `ProductAlreadyExistsException` у повідомленні показує `ProductId`, а не дубльований `title`; виправити разом із наступною зміною товарів.
- Для локального запуску `Storage:RootPath = storage` резолвиться від `src/Api`, тобто файли лягають у `src/Api/storage`; у Docker — `/app/storage`; у тестах — тимчасова тека.

**Відомі відхилення (свідомі):**

- Робота велася переважно прямо в `main`, без окремих feature-гілок і PR; для курсового проєкту це зафіксовано як виняток.
- Історичні коміти `264ec21 fix` і `dacae99 update технічне завдання` не відповідають вимозі до повідомлень, але історію без потреби не переписували.

---

## 14. Відповідність вимогам курсу

| Вимога | Як виконано |
|---|---|
| ≥ 4 persisted-сутності + 1 value object | 4 обов'язкові сутності + `ProductReview`, `User`, `Order`, `OrderItem` + `ProductSpecs` (розділ 3) |
| Main: Id, Title (unique), Description, CreatedAt, UpdatedAt?, Attributes | `Product` (п. 4.2) |
| Group: Id, Name (unique), CreatedAt | `Category` (п. 4.3) |
| Link: складений PK, без сурогатного ключа | `ProductCategory` (п. 4.4) |
| Attachment: Id, OriginalName, MainId | `ProductImage` (п. 4.5) |
| Attributes: ≥ 3 nullable-властивості, jsonb | `ProductSpecs` (п. 4.6) |
| ≥ 7 ендпоінтів | 7 обов'язкових + 22 розширення, разом 29 (розділ 5) |
| Обов'язковий стек | MediatR, FluentValidation, LanguageExt, EF Core + Npgsql, Swagger UI (Swashbuckle), xUnit + Testcontainers (розділ 9) |
| Структура шарів і правила залежностей | Розділ 9.1 |
| Доменні правила (ids, фабрики, UTC, VO) | Розділ 4 |
| Application (CQRS, Either, error hierarchy, Option, repository/query, services) | Розділи 8, 10 |
| Infrastructure (configurations, snake_case, converters, jsonb, delete behaviour, migrations, config) | Розділ 10 |
| Api (ISender, query interfaces, DTO mapping, error→HTTP, ValidationProblemDetails, settings, CORS, Program) | Розділи 8, 10 |
| Правила валідації | Розділ 6 |
| Тестування (WebApplicationFactory, Testcontainers, базовий клас, фабрики даних) | Розділ 11 |
| Обов'язкові тест-сценарії | Розділ 11 |
| Результати (git, README, міграції, без секретів) | Розділ 12 |

---

## 15. Перспектива (поза цим ТЗ)

- Clerk, адмін-панель з інтерфейсом, керування статусами замовлень (Confirmed / Completed).
- Оплата й статуси доставки замовлень.
- Модуль барахолки (`Listing` від користувача).
- Форум (`Topic` / `Post`).
- Адмін-панель модерації.
- Пагінація, сортування та повнотекстовий пошук каталогу; фонове збирання файлів-сиріт у сховищі.

---

## 16. Історія змін

### 3.9 — 05.12.2026

Адмін і склад:

- Політика `AdminOnly`: категорії, товари й зображення змінює лише Admin; зміни відгуків — лише з логіном.
- `AdminSeeder` створює адміна в Development (`admin@niko.local` / `Admin12345`).
- `GET /orders` (#29) для Admin з фільтрами `status` і `userId`.
- `Product.StockQuantity`, міграція `AddProductStock`; `POST /orders` атомарно списує залишок (нестача — 409), скасування повертає.
- Додано 34 тести; разом 153. Зафіксовано 29 ендпоінтів.

### 3.8 — 05.12.2026

JWT-автентифікація покупця:

- Додано `JwtSettings`, `JwtTokenGenerator`, `POST /auth/login`, `GET /users/me`.
- `GET /users/{id}` і `GET /users/{id}/orders` доступні лише самому користувачу або Admin.
- `POST /orders` бере `userId` з JWT; Admin може вказати явно.
- `GET /orders/{id}` і `POST /orders/{id}/cancel` перевіряють власника.
- Додано 4 тести auth/ownership; разом 119.
- Зафіксовано 28 ендпоінтів. Clerk і складські залишки залишаються поза межами.

### 3.7 — 04.12.2026

Покупці й замовлення:

- `User` (п. 4.9, Микола): реєстрація з хешуванням пароля; ендпоінти `POST /users`, `GET /users/{id}` (#20–#21).
- `Product.Price` — обов'язкова ціна товару (п. 4.2, розд. 6), міграція `AddProductPrice`.
- `Order` / `OrderItem` (пп. 4.10–4.11): позиція зберігає назву й ціну на момент покупки; ендпоінти #22–#25; міграція `AddOrders`.
- Ієрархії помилок `UserException` і `OrderException`, правила валідації, поведінка видалення.
- Автентифікацію й оплату свідомо відкладено (розд. 2, 15).
- Зафіксовано 25 ендпоінтів і 115 тестових випадків.

### 3.6 — 01.12.2026

Новий модуль «Відгуки»:

- Сутність `ProductReview` (п. 4.8): рейтинг 1–5, один відгук від автора на товар, каскадне видалення разом із товаром.
- П'ять ендпоінтів `/products/{id}/reviews` (#15–#19); `PUT` — з id відгуку в тілі, як в інших `PUT`.
- `ProductDetailsDto` доповнено полями `reviewsCount` і `averageRating`.
- Ієрархія помилок `ProductReviewException`, правила валідації, міграція `AddProductReviews`.
- `EmptyRouteIdFilter`: порожній id у будь-якому маршруті, зокрема в `GET`, дає `400` з `ValidationProblemDetails` замість `404`.
- Зі згенерованих міграцій прибрано `/// <inheritdoc />`; застарілу примітку про папку `GuitarHub` видалено.
- Зафіксовано 19 ендпоінтів і 83 тестові випадки.

### 3.5 — 28.11.2026

Актуалізація ТЗ під поточний код:

- Додано `PUT /categories` і `POST /products/filter`, DTO `UpdateCategoryDto` і `ProductFilterDto`.
- Назва категорії — `NotEmpty + MaximumLength(255)` без мінімальної довжини 3.
- Шлях зображень — `{productId}/{imageId}{extension}`.
- Невалідний файл повертає `ValidationProblemDetails` з полем `File`.
- Зафіксовано 14 ендпоінтів, 58 тестових випадків, тестову автентифікацію та CI.
- Прибрано застарілі внутрішні planning-документи; актуальними залишаються ТЗ і `README.md`.

### 3.4 — 14.11.2026

Фіксація фактичного стану виконання. Нормативні вимоги, ендпоінти й стек не змінювалися:

- Розд. 12 доповнено таблицею «Стан виконання на 14.11.2026»: усі обов'язкові критерії виконано, крім опційного CI.
- Розд. 13: позначено виконаними етапи 1–3, додано підсумок «Виконано / Залишилося» і перелік свідомих відхилень.
- На той момент зафіксовано 30 інтеграційних тестів (21 обов'язковий сценарій + 9 додаткових); пізніше набір розширено до 58.
- Відкриті питання: глобальний `500`-контракт, формальний прогін критеріїв розд. 12, процес Git (PR/review), рішення щодо `UpdateCategory`.

### 3.3 — 17.10.2026

Внутрішнє рев'ю 3.2 під час проєктування каркаса: частина вимог описувала інші рішення, ніж ухвалені для реалізації, а розд. 10 бракувало деталей, без яких конфігурацію не написати. Виправлено:

**Змінені рішення:**

- **Документація — Swagger UI** (`Swashbuckle.AspNetCore 10.2.3`) замість Scalar (розд. 9.2, 13, 14). Причина: Swashbuckle уже стоїть у проєкті й повністю покриває потреби першого етапу, а `Microsoft.AspNetCore.OpenApi` при цьому не використовується; `AddOpenApi()`/`MapOpenApi()` прибираються.
- **Класи помилок переведено на абстрактну базу** (розд. 8): абстрактна база на кожну сутність (`CategoryException`, `ProductException`, `ProductImageException`) і конкретні нащадки замість ієрархії `*-Error`; мапінг — фабрика `ToObjectResult` зі `switch` і гілкою `_ => throw NotImplementedException(...)`. Випадок «товар із маршруту не знайдено» отримав власний клас `ProductImageOwnerNotFoundException`.
- **Конвенції шарів зафіксовано явно** (розд. 9.1, 10): імена DI-файлів (`ConfigureApplicationServices.cs`, `ConfigureInfrastructureServices.cs`, `ConfigurePersistenceServices.cs` з приватним `AddRepositories`), DbContext `ApplicationDbContext`, автоміграція через `ApplicationDbContextInitialiser` + `Api/Modules/DbModule.cs`, ключ `ConnectionStrings:DefaultConnection`, `Api/Modules/SetupModule.cs` для контролерів і CORS, `ValidationExceptionFilter` у `Api/Modules/Errors/`.
- **Доповнено вимоги до Infrastructure** деталями, без яких конфігурація не працює: `EnableDynamicJson()` для jsonb, `ConfigureWarnings` (`ManyServiceProvidersCreatedWarning`, `PendingModelChangesWarning`), `MigrationsAssembly`, `--output-dir Persistence/Migrations`, конвертер id через `HasConversion(x => x.Value, x => new ProductId(x))`.

**Інше:**

- **Знято позначку з пункту «Доменні примітиви: strongly-typed ids»** (розд. 13): 17.10.2026 шар `Domain` очищено, щоб переписати його з нуля за розд. 4. Старий код лишається в історії Git; виконаними в Етапі 0 лишаються лише Solution, 4 шари і правила залежностей.

**Свідомо не змінювалося:**

- MediatR лишається **12.5.0** (MIT): версії 13+ вимагають ліцензійного ключа й пишуть попередження в лог на кожен перший запит, тому не оновлюємось.
- Обсяг першого етапу не змінювався: 4 сутності, транзакції (`IUnitOfWork`), зображення (`IFileStorage`), `INotificationService`, тести на Testcontainers.

### 3.2 — 16.10.2026

Внутрішнє рев'ю ТЗ 3.1 виявило суперечності й прогалини. Виправлено:

**Суперечності:**

- Шлях файлу зведено до одного вигляду — `products/{productId}/{imageId}{extension}` (текст і дерево розходились; розд. 4.5, 5, 7.1). У версії 3.5 шлях змінено на `{productId}/{imageId}{extension}`.
- Додано `ProductImageError.ImageNotFound`: ендпоінти #11/#12 вимагали `404`, якого ієрархія помилок не могла видати (розд. 8).
- Розділено два формати `400`: валідація DTO/команди → `ValidationProblemDetails`, перевірки файлу → `InvalidFile` → `ProblemDetails` (розд. 6, 8).
- `imageUrl` зафіксовано як відносний; `PublicBaseUrl` лишається необов'язковою базою для клієнта і в `imageUrl` не входить (розд. 7.3).
- Знято суперечність «сховище поза репозиторієм і в `.gitignore`»: локальний дефолт — `storage/` у репозиторії під `.gitignore`, для Docker — зовнішній volume (розд. 7.1).
- Прибрано обіцянку точного пінінгу при діапазонах `x`: усі версії тепер точні й звірені з nuget.org (розд. 9.2).

**Прогалини:**

- Додано приклади тіла й відповіді `PUT /products` та таблицю DTO (розд. 5).
- Визначено правило `SortOrder` і порядок сортування в списках (розд. 5, 7.5).
- Названо механізм перевірки реального типу файлу — magic bytes, без сторонніх бібліотек (розд. 7.5).
- `DELETE /products/{id}` тепер best-effort прибирає теку зображень (розд. 5, 7.5).
- Зафіксовано, що зображення шукається за парою `{productId, imageId}` (розд. 5, 7.5).
- Названо межу транзакції (`IUnitOfWork`), щоб `commit`/`rollback` мали власника, а Application лишався без EF (розд. 8, 10).
- `Category.Name` отримав мінімальну довжину 3 (розд. 4.3, 6).
- У стек додано тестові пакети: `Mvc.Testing`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `coverlet.collector` (розд. 9.2).
- Розділ 11 доповнено сценаріями для зображень (віддача байтів, видалення, чужий `imageId`, підроблений тип).
- Розділ 13 позначено виконані пункти Етапу 0; розділ 12 уточнено щодо якості повідомлень комітів.

### 3.1 — 16.10.2026

Початкова версія ТЗ.