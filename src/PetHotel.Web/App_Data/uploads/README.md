# Private uploads

Development avatars are stored in `avatars/`, outside `wwwroot`, with server-generated
references in Identity. The authenticated `/Account/Avatar` endpoint checks ownership
or current ADMIN permission; there is no static upload mapping.

JPEG/PNG uploads are limited to 2 MiB, 4096 px per side and 4 megapixels, decoded and
re-encoded as a 256 px square JPEG without original metadata. Files are never executed.

For staging/production set `Uploads:AvatarRoot` (environment: `Uploads__AvatarRoot`) to
an existing private persistent directory outside the application tree, writable only
by the application identity. Back up this directory together with the database.
The Docker image excludes `App_Data`; deployment must provision/mount storage before
enabling avatar uploads. Missing storage fails avatar file operations closed.

Replacement/deletion commits the SQL reference before removing the old file. Failed
pre-commit writes remove the new file. An uncertain commit or failed cleanup retains
files; cleanup failures log `AVATAR_PRIVATE_FILE_CLEANUP_DEFERRED`. Reconcile unreferenced
files against database references during authorized maintenance, never delete a directory
or database to recover. No automatic background purge is installed.

User files are ignored by Git and excluded from Docker builds.
