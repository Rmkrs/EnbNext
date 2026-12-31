namespace EnbNext.Net7.Tests;

/// <summary>What retail's own listing does; <see cref="EnbCameraTestWorld"/> replays it.</summary>
internal static class EnbCameraTraceETests
{
    internal const string Trace = """
        # seen from behind the gate
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 30 11 400 0 0 0
        ev 22
        run 2 16
        = 1 976b1b07 44374449 c4f20713 43f53e58 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 1
        set gate 30
        ev 6
        run 1 16
        = 3 c0bca823 4499d3ce c4f710dc 43470424 3f0ea149 3f2017b1 3ed0ddbf 3eba1568 - -
        ev 3
        run 1 16
        = 3 f5734727 448eb5a2 c50d195c c3064d86 3f72f5ee 3e2bdb75 3d3e32c7 3e8671f0 - -
        ev 3
        run 2 16
        = 0 3726ae00 448eb5a2 c50d195c c3064d86 3f7784ce 3d8bab58 3c8dc92c 3e7b4503 map,13.1e.0 -
        run 2 16
        = 0 7ad47486 448eb5a2 c50d195c c3064d86 3f7784ce 3d8bab58 3c8dc92c 3e7b4503 - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 2
        set gate 30
        ev 6
        run 1 16
        = 3 30d06a60 449786bd c50a09ed 43573996 3ed1ac29 bebb0521 bf0e74bc 3f1fb5f4 - -
        ev 3
        run 1 16
        = 3 9479e0f0 449786bd c50a09ed 43573996 3ee184ac beaa79f3 bf00b555 3f2a43b7 - -
        ev 3
        run 2 16
        = 3 40747978 449786bd c50a09ed 43573996 3f159fe7 be360ec1 be6beeb7 3f41e6dc - -
        run 2 16
        = 0 b027bed8 449786bd c50a09ed 43573996 3f159fe7 be360ec1 be6beeb7 3f41e6dc map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 2
        set gate 30
        ev 6
        run 1 16
        = 3 62f43a52 449b917f c4f7cc32 436dc0d4 3f08dc33 3f14fab6 3ee70e85 3ed442c0 - -
        ev 3
        run 1 16
        = 3 295639bd 449d1dfd c50e086e c2c95eb8 3f62b8a8 3ea0b28f 3dea26b2 3ea52d4e - -
        ev 3
        run 2 16
        = 0 8c0457dc 449d1dfd c50e086e c2c95eb8 3f68dce8 3e89bf56 3db7e043 3e9b6bfd map,13.1e.0 -
        run 2 16
        = 0 8c6af832 449d1dfd c50e086e c2c95eb8 3f68dce8 3e89bf56 3db7e043 3e9b6bfd - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 3
        set gate 30
        ev 6
        run 1 16
        = 3 b7e67964 4497872e c50a09e9 4357419c 3ed1a6a5 bebb0016 bf0e7651 3f1fb7d5 - -
        ev 3
        run 1 16
        = 3 5faba86a 4497872e c50a09e9 4357419c 3ee17d6f beaa73c4 bf00b6e2 3f2a467b - -
        ev 3
        run 2 16
        = 3 78c44618 4497872e c50a09e9 4357419c 3f1599ab be35ff3b be6beba5 3f41ecd0 - -
        run 2 16
        = 0 55997e94 4497872e c50a09e9 4357419c 3f1599ab be35ff3b be6beba5 3f41ecd0 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 3
        set gate 30
        ev 6
        run 1 16
        = 3 1fcb67fe 449b91c7 c4f7cc89 436dc8da 3f08db56 3f14f7fe 3ee7122a 3ed448a3 - -
        ev 3
        run 1 16
        = 3 fc3c9c99 44aa3b4c c4ea7d84 c28c2b4c 3efa6ada 3f494596 3ea43226 3e4c49d9 - -
        ev 3
        run 2 16
        = 0 41ca7030 44aa3b4c c4ea7d84 c28c2b4c 3edcc470 3f52e5ac 3ea6ebaa 3e2ebb8c map,13.1e.0 -
        run 2 16
        = 0 e922a796 44aa3b4c c4ea7d84 c28c2b4c 3edcc470 3f52e5ac 3ea6ebaa 3e2ebb8c - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 4
        set gate 30
        ev 6
        run 1 16
        = 3 44432d2c 4497879e c50a09e4 435749a2 3ed1a11c bebafb13 bf0e77eb 3f1fb9b0 - -
        ev 3
        run 1 16
        = 3 609af8a4 4497879e c50a09e4 435749a2 3ee17629 beaa6da2 bf00b879 3f2a4939 - -
        ev 3
        run 2 16
        = 3 47672552 4497879e c50a09e4 435749a2 3f15936b be35efda be6be8cc 3f41f2bf - -
        run 2 16
        = 0 9d7214d8 4497879e c50a09e4 435749a2 3f15936b be35efda be6be8cc 3f41f2bf map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 4
        set gate 30
        ev 6
        run 1 16
        = 3 5d87f518 449b9210 c4f7ccdf 436dd0e0 3f08da77 3f14f548 3ee715d1 3ed44e81 - -
        ev 3
        run 1 16
        = 3 3ff3fb4d 44a496f6 c4e6c952 c2a67f84 3ede5fe6 3f543f41 3e9fb022 3e274ec2 - -
        ev 3
        run 2 16
        = 0 baa2dc34 44a496f6 c4e6c952 c2a67f84 3eb8c327 3f5dad89 3ea3ad28 3e086b73 map,13.1e.0 -
        run 2 16
        = 0 0952a36a 44a496f6 c4e6c952 c2a67f84 3eb8c327 3f5dad89 3ea3ad28 3e086b73 - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 5
        set gate 30
        ev 6
        run 1 16
        = 3 efadf788 4497880f c50a09e0 435751a9 3ed19b97 bebaf607 bf0e797f 3f1fbb91 - -
        ev 3
        run 1 16
        = 3 f3df44b8 4497880f c50a09e0 435751a9 3ee16eec beaa6774 bf00ba07 3f2a4bfd - -
        ev 3
        run 2 16
        = 3 a0b7c392 4497880f c50a09e0 435751a9 3f158d2f be35e053 be6be5b9 3f41f8b3 - -
        run 2 16
        = 0 4ef693b0 4497880f c50a09e0 435751a9 3f158d2f be35e053 be6be5b9 3f41f8b3 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 5
        set gate 30
        ev 6
        run 1 16
        = 3 3a4ec337 449b9258 c4f7cd36 436dd8e7 3f08d99a 3f14f290 3ee71975 3ed45464 - -
        ev 3
        run 1 16
        = 3 2acabb34 449e3f93 c4e4a2d0 c2c41754 3ec01bc0 3f5ea06e 3e96d6b3 3e02294a - -
        ev 3
        run 2 16
        = 0 63f06080 449e3f93 c4e4a2d0 c2c41754 3e91b454 3f6751f9 3e9c5f9a 3dc4fe5f map,13.1e.0 -
        run 2 16
        = 0 7cd49786 449e3f93 c4e4a2d0 c2c41754 3e91b454 3f6751f9 3e9c5f9a 3dc4fe5f - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 6
        set gate 30
        ev 6
        run 1 16
        = 3 00fe19fb 4497887f c50a09db 435759af 3ed1960f bebaf105 bf0e7b18 3f1fbd6c - -
        ev 3
        run 1 16
        = 3 7c736667 4497887f c50a09db 435759af 3ee167a6 beaa6150 bf00bb9c 3f2a4ebb - -
        ev 3
        run 2 16
        = 3 3fe71022 4497887f c50a09db 435759af 3f1586f1 be35d0f5 be6be2de 3f41fea2 - -
        run 2 16
        = 0 7d774ff4 4497887f c50a09db 435759af 3f1586f1 be35d0f5 be6be2de 3f41fea2 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 6
        set gate 30
        ev 6
        run 1 16
        = 3 7c27f7c4 449b92a0 c4f7cd8d 436de0ee 3f08d8be 3f14efd8 3ee71d1a 3ed45a48 - -
        ev 3
        run 1 16
        = 3 ef9e71ad 44ab1a98 c50a9dcc c2881938 3f4d2fc9 3ee54fec 3e45e9c6 3eb1174e - -
        ev 3
        run 2 16
        = 0 9e8f78bc 44ab1a98 c50a9dcc c2881938 3f51267d 3ee1a075 3e34cce5 3ea798ee map,13.1e.0 -
        run 2 16
        = 0 c7f90cce 44ab1a98 c50a9dcc c2881938 3f51267d 3ee1a075 3e34cce5 3ea798ee - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 7
        set gate 30
        ev 6
        run 1 16
        = 3 5018e7a5 449788f0 c50a09d6 435761b6 3ed19086 bebaec00 bf0e7cb4 3f1fbf47 - -
        ev 3
        run 1 16
        = 3 38547001 449788f0 c50a09d6 435761b6 3ee16061 beaa5b2b bf00bd33 3f2a5179 - -
        ev 3
        run 2 16
        = 3 4bc1c133 449788f0 c50a09d6 435761b6 3f1580af be35c181 be6bdfea 3f420495 - -
        run 2 16
        = 0 514d9bfc 449788f0 c50a09d6 435761b6 3f1580af be35c181 be6bdfea 3f420495 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 7
        set gate 30
        ev 6
        run 1 16
        = 3 63f568ab 449b92e8 c4f7cde4 436de8f4 3f08d7e2 3f14ed1f 3ee720c0 3ed4602b - -
        ev 3
        run 1 16
        = 3 879dec43 44a59e40 c4e75121 c2a1b2d4 3ee354fe 3f526695 3ea0c4fa 3e2db4f3 - -
        ev 3
        run 2 16
        = 0 05d92548 44a59e40 c4e75121 c2a1b2d4 3ebf243e 3f5be6d5 3ea486cf 3e0f023f map,13.1e.0 -
        run 2 16
        = 0 3b0951e6 44a59e40 c4e75121 c2a1b2d4 3ebf243e 3f5be6d5 3ea486cf 3e0f023f - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 8
        set gate 30
        ev 6
        run 1 16
        = 3 1ecd9cba 44a07904 c4f9dca0 433044ba be5a71ab 3f1390bf 3f3d620c be8c2c79 - -
        ev 3
        run 1 16
        = 3 819160f0 44a07904 c4f9dca0 433044ba be362614 3f1bfa5f 3f3de4e2 be5dc163 - -
        ev 3
        run 2 16
        = 3 adccddbd 44a07904 c4f9dca0 433044ba 3cc6a207 3f3bbe52 3f2dd475 3cb7e992 - -
        run 2 16
        = 0 fc033b28 44a07904 c4f9dca0 433044ba 3cc6a207 3f3bbe52 3f2dd475 3cb7e992 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 8
        set gate 30
        ev 6
        run 1 16
        = 3 f8da7763 448f1ea2 c5084581 4346cbf7 3f4a8328 3e8ec504 3e395b2d 3f0375b2 - -
        ev 3
        run 1 16
        = 3 33331aef 4492e136 c4e4e342 c2f92504 3e84f93b 3f6e6df9 3e7baea5 3d8c5d59 - -
        ev 3
        run 2 16
        = 0 77f8bc44 4492e136 c4e4e342 c2f92504 3e0a29ec 3f74494a 3e874985 3d190824 map,13.1e.0 -
        run 2 16
        = 0 4a10dbda 4492e136 c4e4e342 c2f92504 3e0a29ec 3f74494a 3e874985 3d190824 - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 9
        set gate 30
        ev 6
        run 1 16
        = 3 2aa25d3d 4495c6a3 c509ab17 43303cb4 3ee7eb07 bed557e7 bf0899fd 3f147ea5 - -
        ev 3
        run 1 16
        = 3 e12ab5e4 4495c6a3 c509ab17 43303cb4 3efebf87 becaa551 bef60640 3f1aa3d4 - -
        ev 3
        run 2 16
        = 3 580abb58 4495c6a3 c509ab17 43303cb4 3f2fb651 be839b4d be7450c5 3f2318c0 - -
        run 2 16
        = 0 1f0ed048 4495c6a3 c509ab17 43303cb4 3f2fb651 be839b4d be7450c5 3f2318c0 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 9
        set gate 30
        ev 6
        run 1 16
        = 3 ca4d4cde 4499d04a c4f71127 4346c3f2 3f0eadf3 3f202689 3ed0b16f 3eb9ed30 - -
        ev 3
        run 1 16
        = 3 f3eb208b 44864e6a c50a357f c319e908 3f7a6dc7 3d3ab29c 3c1a5c4c 3e4f0d94 - -
        ev 3
        run 2 16
        = 0 afde2928 44864e6a c50a357f c319e908 3f7991c4 bde4cc90 bcb3b60d 3e440679 map,13.1e.0 -
        run 2 16
        = 0 eaba0566 44864e6a c50a357f c319e908 3f7991c4 bde4cc90 bcb3b60d 3e440679 - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 10
        set gate 30
        ev 6
        run 1 16
        = 3 55fcf71c 44978a42 c50a09c8 435779c7 3ed17feb bebadcee bf0e8177 3f1fc4de - -
        ev 3
        run 1 16
        = 3 14537e42 44978a42 c50a09c8 435779c7 3ee14a9a beaa48b4 bf00c1ec 3f2a59b9 - -
        ev 3
        run 2 16
        = 3 15b67b32 44978a42 c50a09c8 435779c7 3f156df2 be35932c be6bd6fc 3f421668 - -
        run 2 16
        = 0 5d5b6f38 44978a42 c50a09c8 435779c7 3f156df2 be35932c be6bd6fc 3f421668 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 10
        set gate 30
        ev 6
        run 1 16
        = 3 ff44530e 449b93c0 c4f7cee9 436e0105 3f08d54d 3f14e4f8 3ee72baa 3ed471d1 - -
        ev 3
        run 1 16
        = 3 32383c56 44a69fc3 c50c4dc3 c29d011c 3f552bb0 3ecdffd3 3e297c3b 3eaf62ad - -
        ev 3
        run 2 16
        = 0 775b9d10 44a69fc3 c50c4dc3 c29d011c 3f5a3b08 3ec4664e 3e154094 3ea5d7b1 map,13.1e.0 -
        run 2 16
        = 0 89f1ec7a 44a69fc3 c50c4dc3 c29d011c 3f5a3b08 3ec4664e 3e154094 3ea5d7b1 - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 11
        set gate 30
        ev 6
        run 1 16
        = 3 2bde1e0b 44a23c51 c4fa9ac4 435781cc be3a706d 3f03fd3a 3f4a1c29 be8ebe5c - -
        ev 3
        run 1 16
        = 3 fc3e3e84 44a23c51 c4fa9ac4 435781cc be105c10 3f07dfbe 3f4ec612 be5bafeb - -
        ev 3
        run 2 16
        = 3 7a3ea87b 44a23c51 c4fa9ac4 435781cc 3d74a5a0 3f1a6313 3f4aa487 3da08ea8 - -
        run 2 16
        = 0 5ee0050c 44a23c51 c4fa9ac4 435781cc 3d74a5a0 3f1a6313 3f4aa487 3da08ea8 map,13.1e.0 -
        ev 22
        run 2 16
        = 1 33ee4b08 444de1b3 c4fdf17a 43d7af99 3ebe1a0c beb2090f bf293e69 3f0d2fd3 - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 11
        set gate 30
        ev 6
        run 1 16
        = 3 430c53fc 4490e26a c508a401 436e090a 3f3dd215 3e8c4f40 3e596981 3f1310b2 - -
        ev 3
        run 1 16
        = 3 f6b5ceae 44a07b1e c4e5305c c2b9ac20 3ecac91f 3f5b242f 3e9a5dde 3e0ed870 - -
        ev 3
        run 2 16
        = 0 87bc9e6c 44a07b1e c4e5305c c2b9ac20 3e9f80d3 3f642759 3e9f5356 3ddec534 map,13.1e.0 -
        run 2 16
        = 0 8dd10712 44a07b1e c4e5305c c2b9ac20 3e9f80d3 3f642759 3e9f5356 3ddec534 - -
        ev 22
        run 2 16
        = 1 249a417f 44d006f9 c507c76f 42d78c48 3f1a0a65 3efacb5d 3ee62a23 3ee29e8d - -
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        fixed 30 1120 -2050 250 0 0.6 0 0.8 0 0 0
        bank 30 0.7
        set seed 12
        set gate 30
        ev 6
        run 1 16
        = 3 55fe0a17 44a07741 c4f9dcc7 433024a2 be5a9255 3f139c08 3f3d5693 be8c2e35 - -
        ev 3
        run 1 16
        = 3 bb75255f 44a07741 c4f9dcc7 433024a2 be364d58 3f1c08e5 3f3dd5e3 be5dcb02 - -
        ev 3
        run 2 16
        = 3 9809a326 44a07741 c4f9dcc7 433024a2 3cc54cba 3f3bd708 3f2dba82 3cb67a46 - -
        run 2 16
        = 0 3c4886f8 44a07741 c4f9dcc7 433024a2 3cc54cba 3f3bd708 3f2dba82 3cb67a46 map,13.1e.0 -
        # it leans while it warps
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        lean
        obj 60 37 60 0 0 0
        fixed 60 60000 3000 100 0 0 0 1 0 0 0
        obj 61 37 60 0 0 0
        fixed 61 90000 40000 100 0 0 0 1 0 0 0
        route 0 60
        bank 9 0.6
        set seed 5
        ev 2
        run 10 33
        = 2 030e09a4 44719122 c4ef650d 43bcf3a5 bc90074f 3f18b455 3f4bbff9 bdd114ee - -
        run 10 33
        = 2 589e8207 44832208 c4ee770c 43a902b8 3e12050e 3f298c2f 3f3b1a40 3da9a40b - -
        run 10 33
        = 2 29474f05 448840ce c4ee014d 439f2526 3e546332 3f2f4e66 3f2dff38 3e2562a6 - -
        run 10 33
        = 2 4158f14a 448b2e8d c4edbdf4 43998090 3e65e697 3f332c55 3f26eb87 3e3e76dd - -
        run 10 33
        = 2 cbc7f82a 448cfe9e c4ed9443 43960268 3e5dbfd2 3f36f500 3f23b915 3e3af14d - -
        run 10 33
        = 2 8a874303 448e2be4 c4ed7932 4393bdee 3e46d335 3f3ac3b5 3f228c69 3e27eb32 - -
        ev 3
        run 5 33
        = 2 8a0835cb 4490c306 c4ed3da0 438ec037 3e0a1411 3f415d6b 3f219f6c 3de6d2df - -
        line 9 1000 -2000 300 60000 3000 100 3
        run 10 50
        = 2 b7449c6b 4490c306 c4ed3da0 438ec037 3f018f59 befece01 befcdfea 3f00941f - -
        run 10 50
        = 2 97bbcdf3 4490c306 c4ed3da0 438ec037 3f037097 bef96774 bef8f48a 3f033408 - -
        run 10 50
        = 2 b16767f4 4490c306 c4ed3da0 438ec037 3f040230 bef7b9eb bef7b947 3f0401d9 - -
        run 10 50
        = 2 de1ad721 4490c306 c4ed3da0 438ec037 3f044876 bef6e8aa bef71f15 3f04659f - -
        run 10 50
        = 2 48009ddf 4490c306 c4ed3da0 438ec037 3f0471d8 bef66cd0 bef6c3a2 3f04a084 - -
        run 10 50
        = 2 433d32e3 4490c306 c4ed3da0 438ec037 3f048d1f bef61af5 bef6871f 3f04c761 - -
        run 10 50
        = 2 9b60982c 4490c306 c4ed3da0 438ec037 3f04a073 bef5e0d5 bef65c1c 3f04e2f2 - -
        run 10 50
        = 2 7cad7c18 4490c306 c4ed3da0 438ec037 3f04aedd bef5b56c bef63bf7 3f04f785 - -
        run 10 50
        = 2 ef44db27 4490c306 c4ed3da0 438ec037 3f04ba06 bef593c5 bef6230a 3f050775 - -
        run 10 50
        = 2 cb85db95 4490c306 c4ed3da0 438ec037 3f04c2ec bef578ea bef60f22 3f05142c - -
        run 10 50
        = 2 394ce086 4490c306 c4ed3da0 438ec037 3f04ca2e bef562ff bef5fee1 3f051e8c - -
        run 10 50
        = 2 198fe500 46918a70 c4170653 4399a8db 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 a346a804 469d37b4 c3eeb7aa 43972056 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 6b043cb0 46a8e4f9 c3af62ad 439497d1 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 549af67a 46b4923d c3601b6c 43920f4c 3f0a39df beba1eee bed96598 3f211a30 - -
        run 10 50
        = 2 2e569327 46c03f82 c2c2e2e5 438f86c8 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 2afc5a54 46cbecc7 41e9c3e0 438cfe42 3f0a39df beba1eef bed96598 3f211a30 - -
        run 10 50
        = 2 261a7d14 46d79a0b 431be27e 438a75be 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 de7b0db3 46e34750 438d4637 4387ed39 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 ba1abbc0 46eef494 43cc9b2f 438564b4 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 2d733b76 46faa1d9 4405f813 4382dc2f 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 893de7ed 4703278f 4425a293 438053aa 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 6afd246a 4708fe31 44454d0f 437b964a 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 8468464a 470ed4d4 4464f78b 43768540 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 21f34a8c 4714ab76 44825106 43717436 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 74d4c544 471a8218 44922644 436c632c 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 c92db7bf 472058bb 44a1fb82 43675222 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 64879668 47262f5d 44b1d0c2 43624118 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 8c768dfb 472c05ff 44c1a600 435d3010 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 670cf0ef 4731dca1 44d17b3e 43581f06 3f0a39e0 beba1eef bed96598 3f211a31 - -
        route 1 61
        line 9 60000 3000 100 90000 40000 100 3
        run 10 50
        = 2 14fa423f 476d959d 457121de 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 eece026a 47714651 459cfa01 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 6140f8c7 4774f705 45c16313 43270d06 3f23ec01 bdfd1616 be131af9 3f3e8ecd - -
        run 10 50
        = 2 24e7af23 4778a7b9 45e5cc24 43270d06 3f23ec01 bdfd1616 be131af9 3f3e8ecd - -
        run 10 50
        = 2 4fdfc1fd 477c586d 46051a9a 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 bc75c6f6 47800491 46174f24 43270d06 3f23ec01 bdfd1616 be131af9 3f3e8ecd - -
        run 10 50
        = 2 dd270b6a 4781dceb 462983ac 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 989c7fdc 4783b545 463bb835 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 73725917 47858d9f 464decbe 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 47f597d9 478765f9 46602147 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 b30247c0 47893e53 467255d0 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 a945153f 478b16ad 4682452d 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 7b9b0528 478cef07 468b5f71 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 c9d46f75 478ec761 469479b5 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 5ba15058 47909fbb 469d93fa 43270d06 3f23ec02 bdfd1612 be131af6 3f3e8ece - -
        run 10 50
        = 2 6487be63 47927815 46a6ae3e 43270d06 3f23ec02 bdfd1610 be131af6 3f3e8ece - -
        run 10 50
        = 2 50412c28 4794506f 46afc883 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 35671fb2 479628c9 46b8e2c7 43270d06 3f23ec02 bdfd1611 be131af5 3f3e8ecd - -
        run 10 50
        = 2 d856f11f 47980123 46c1fd0c 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 56c835ad 4799d97d 46cb1750 43270d06 3f23ec02 bdfd160e be131af4 3f3e8ecd - -
        run 10 50
        = 2 6a6029de 479bb1d7 46d43195 43270d06 3f23ec02 bdfd1612 be131af6 3f3e8ece - -
        run 10 50
        = 2 8486d1f2 479d8a31 46dd4bd9 43270d06 3f23ec02 bdfd1610 be131af6 3f3e8ece - -
        run 10 50
        = 2 573da069 479f628b 46e6661e 43270d06 3f23ec02 bdfd1610 be131af6 3f3e8ece - -
        run 10 50
        = 2 00a6a0a7 47a13ae5 46ef8062 43270d06 3f23ec02 bdfd160c be131af3 3f3e8ece - -
        ev 4
        run 10 50
        = 1 c3d0e608 47a25d89 46f51a39 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 64b8191f 47a42ec2 46fe114d 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 e78209a6 47a60702 4703958c 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 0d061522 47a7df5b 470822ad 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 db545090 47a9b7b5 470cafd0 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 3a15cd2c 47ab900f 47113cf2 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        """;
}
