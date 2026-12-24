# Database schema

Open this file in VS Code and press **Ctrl+Shift+V** to preview the Mermaid diagram.

```mermaid
erDiagram
    User ||--o{ UserRating : "logical user association"
    MediaItems ||--o{ UserRating : "logical media association"

    User {
        TEXT Id PK
        TEXT Username
        TEXT Email UK
        TEXT PasswordHash
    }

    MediaItems {
        TEXT Id PK
        TEXT Title
        TEXT Description
        INTEGER Year
        TEXT Genres "JSON array stored as text"
        TEXT PosterUrl
        TEXT BackdropUrl
        TEXT VideoId
        INTEGER MovieLensItemId UK
        REAL RatingAvg
    }

    UserRating {
        TEXT UserId PK
        TEXT MediaId PK
        INTEGER MovieLensItemId
        REAL Rating
        TEXT UpdatedAt
    }
```

`PK` means primary key and `UK` means unique key. `UserRating` has a composite primary key made from `(UserId, MediaId)`, so each account has one current rating per catalog item. `User.Email` and the nullable `MediaItems.MovieLensItemId` are unique.

The two diagram lines describe how the application uses `UserRating.UserId` and `UserRating.MediaId`. The SQLite database does **not** declare foreign-key constraints for those columns, so these links are logical associations rather than enforced database relationships.

The Tracker creates this schema on startup from `AppDbContext` and its catalog configuration, plus the ratings table initialization in `Program.cs`.
