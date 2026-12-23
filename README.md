# libhac-reader

The parts of [LibHac](https://git.ryujinx.app/projects/LibHac) that open Nintendo Switch packages (XCI, NSP, NCA, NSO,
RomFS and the patches between a game and its update), taken at revision `aa8a40f410f7b9fc7b6eee5107bf66821d0ecef6`, as a
library that only reads.

- It holds no keys. LibHac's own source carries a few values that belong to Nintendo (key vectors used to test master
  keys, the public key of game card headers); they are left out here, together with the code that used them. Every key
  comes from the key file of the person who runs a program built with it.
- Signatures are not checked, because the values to check them with are not here.
- The parts for save data, the emulated file system server, and everything else a package reader does not need are left
  out.

    dotnet build src/LibHac

MIT, see `LICENSE`; LibHac is by Alex Barney. Built with AI assistance (Claude and other LLMs).
