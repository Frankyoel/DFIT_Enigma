import 'dart:convert';
import 'dart:typed_data';

/// Verificador de contraseñas compatible con ASP.NET Core Identity PasswordHasher<T>
/// (formatos PBKDF2 V2 y V3: HMAC-SHA1, HMAC-SHA256, HMAC-SHA512) y texto plano legado.
class PasswordVerifier {
  static const String _hashPrefix = 'AQ';

  /// Verifica si [providedPassword] coincide con [storedValue] almacenado en Firestore.
  /// Soporta:
  /// 1. Hashes PBKDF2 de ASP.NET Core Identity (V2/V3) sobre texto plano.
  /// 2. Hashes PBKDF2 sobre SHA-256 hex (si se registró con pre-hash en frontend).
  /// 3. Contraseñas legadas en texto plano.
  static bool verify(String storedValue, String providedPassword) {
    if (storedValue.isEmpty || providedPassword.isEmpty) return false;

    if (_verifySingle(storedValue, providedPassword)) {
      return true;
    }

    // Compatibilidad con cuentas registradas mediante pre-hash SHA-256 en frontend
    final sha256Hex = _sha256Hex(providedPassword);
    return _verifySingle(storedValue, sha256Hex);
  }

  /// Determina si el valor tiene el formato de hash de ASP.NET Core Identity.
  static bool isHashed(String storedValue) {
    return storedValue.length >= 40 && storedValue.startsWith(_hashPrefix);
  }

  static bool _verifySingle(String storedValue, String candidate) {
    if (!isHashed(storedValue)) {
      return storedValue == candidate;
    }

    try {
      final decoded = base64Decode(storedValue);
      if (decoded.isEmpty) return false;

      final formatMarker = decoded[0];
      if (formatMarker == 0x01) {
        return _verifyV3(decoded, candidate);
      } else if (formatMarker == 0x00) {
        return _verifyV2(decoded, candidate);
      }
      return false;
    } catch (_) {
      return false;
    }
  }

  static bool _verifyV3(Uint8List decoded, String password) {
    if (decoded.length < 13) return false;

    final prf = _readUInt32BE(decoded, 1);
    final iterCount = _readUInt32BE(decoded, 5);
    final saltLength = _readUInt32BE(decoded, 9);

    if (saltLength < 16 || decoded.length < 13 + saltLength) return false;
    final subkeyLength = decoded.length - 13 - saltLength;
    if (subkeyLength < 16) return false;

    final salt = decoded.sublist(13, 13 + saltLength);
    final expectedSubkey = decoded.sublist(13 + saltLength);

    final actualSubkey = _pbkdf2(
      prf: prf,
      passwordBytes: utf8.encode(password),
      salt: salt,
      iterations: iterCount,
      keyLength: expectedSubkey.length,
    );

    return _constantTimeEquals(actualSubkey, expectedSubkey);
  }

  static bool _verifyV2(Uint8List decoded, String password) {
    const saltLength = 16;
    const subkeyLength = 32;
    if (decoded.length != 1 + saltLength + subkeyLength) return false;

    final salt = decoded.sublist(1, 1 + saltLength);
    final expectedSubkey = decoded.sublist(1 + saltLength);

    final actualSubkey = _pbkdf2(
      prf: 0, // HMAC-SHA1
      passwordBytes: utf8.encode(password),
      salt: salt,
      iterations: 1000,
      keyLength: subkeyLength,
    );

    return _constantTimeEquals(actualSubkey, expectedSubkey);
  }

  static int _readUInt32BE(Uint8List bytes, int offset) {
    return (bytes[offset] << 24) |
        (bytes[offset + 1] << 16) |
        (bytes[offset + 2] << 8) |
        bytes[offset + 3];
  }

  static bool _constantTimeEquals(Uint8List a, Uint8List b) {
    if (a.length != b.length) return false;
    var diff = 0;
    for (var i = 0; i < a.length; i++) {
      diff |= a[i] ^ b[i];
    }
    return diff == 0;
  }

  static String _sha256Hex(String input) {
    final digest = _sha256(Uint8List.fromList(utf8.encode(input)));
    final sb = StringBuffer();
    for (final b in digest) {
      sb.write(b.toRadixString(16).padLeft(2, '0'));
    }
    return sb.toString();
  }

  static Uint8List _pbkdf2({
    required int prf,
    required List<int> passwordBytes,
    required Uint8List salt,
    required int iterations,
    required int keyLength,
  }) {
    final hashLen = switch (prf) {
      0 => 20, // SHA-1
      1 => 32, // SHA-256
      2 => 64, // SHA-512
      _ => throw UnsupportedError('PRF no soportado: $prf'),
    };

    final blockSize = prf == 2 ? 128 : 64;
    final key = Uint8List.fromList(passwordBytes);
    final normalizedKey = key.length > blockSize ? _hash(prf, key) : key;

    final ipad = Uint8List(blockSize)..fillRange(0, blockSize, 0x36);
    final opad = Uint8List(blockSize)..fillRange(0, blockSize, 0x5c);
    for (var i = 0; i < normalizedKey.length; i++) {
      ipad[i] ^= normalizedKey[i];
      opad[i] ^= normalizedKey[i];
    }

    Uint8List hmac(Uint8List data) {
      final inner = Uint8List(blockSize + data.length)
        ..setRange(0, blockSize, ipad)
        ..setRange(blockSize, blockSize + data.length, data);
      final innerHash = _hash(prf, inner);

      final outer = Uint8List(blockSize + innerHash.length)
        ..setRange(0, blockSize, opad)
        ..setRange(blockSize, blockSize + innerHash.length, innerHash);
      return _hash(prf, outer);
    }

    final numBlocks = (keyLength + hashLen - 1) ~/ hashLen;
    final derived = Uint8List(numBlocks * hashLen);

    for (var block = 1; block <= numBlocks; block++) {
      final saltBlock = Uint8List(salt.length + 4)
        ..setRange(0, salt.length, salt)
        ..[salt.length] = (block >> 24) & 0xff
        ..[salt.length + 1] = (block >> 16) & 0xff
        ..[salt.length + 2] = (block >> 8) & 0xff
        ..[salt.length + 3] = block & 0xff;

      var u = hmac(saltBlock);
      final t = Uint8List.fromList(u);

      for (var i = 1; i < iterations; i++) {
        u = hmac(u);
        for (var j = 0; j < hashLen; j++) {
          t[j] ^= u[j];
        }
      }

      derived.setRange((block - 1) * hashLen, block * hashLen, t);
    }

    return derived.sublist(0, keyLength);
  }

  static Uint8List _hash(int prf, Uint8List data) {
    return switch (prf) {
      0 => _sha1(data),
      1 => _sha256(data),
      2 => _sha512(data),
      _ => throw UnsupportedError('PRF no soportado: $prf'),
    };
  }

  // ==================== SHA-1 ====================
  static Uint8List _sha1(Uint8List data) {
    int rotl(int v, int n) => ((v << n) | (v >>> (32 - n))) & 0xffffffff;

    final bitLen = data.length * 8;
    final padLen = ((data.length + 8) ~/ 64 + 1) * 64;
    final padded = Uint8List(padLen)..setRange(0, data.length, data);
    padded[data.length] = 0x80;
    final bd = ByteData.sublistView(padded)..setUint64(padLen - 8, bitLen, Endian.big);

    var h0 = 0x67452301;
    var h1 = 0xefcdab89;
    var h2 = 0x98badcfe;
    var h3 = 0x10325476;
    var h4 = 0xc3d2e1f0;

    final w = List<int>.filled(80, 0);
    for (var i = 0; i < padLen; i += 64) {
      for (var t = 0; t < 16; t++) {
        w[t] = bd.getUint32(i + t * 4, Endian.big);
      }
      for (var t = 16; t < 80; t++) {
        w[t] = rotl(w[t - 3] ^ w[t - 8] ^ w[t - 14] ^ w[t - 16], 1);
      }

      var a = h0, b = h1, c = h2, d = h3, e = h4;
      for (var t = 0; t < 80; t++) {
        int f, k;
        if (t < 20) {
          f = (b & c) | ((~b & 0xffffffff) & d);
          k = 0x5a827999;
        } else if (t < 40) {
          f = b ^ c ^ d;
          k = 0x6ed9eba1;
        } else if (t < 60) {
          f = (b & c) | (b & d) | (c & d);
          k = 0x8f1bbcdc;
        } else {
          f = b ^ c ^ d;
          k = 0xca62c1d6;
        }
        final temp = (rotl(a, 5) + f + e + k + w[t]) & 0xffffffff;
        e = d;
        d = c;
        c = rotl(b, 30);
        b = a;
        a = temp;
      }
      h0 = (h0 + a) & 0xffffffff;
      h1 = (h1 + b) & 0xffffffff;
      h2 = (h2 + c) & 0xffffffff;
      h3 = (h3 + d) & 0xffffffff;
      h4 = (h4 + e) & 0xffffffff;
    }

    final out = Uint8List(20);
    ByteData.sublistView(out)
      ..setUint32(0, h0, Endian.big)
      ..setUint32(4, h1, Endian.big)
      ..setUint32(8, h2, Endian.big)
      ..setUint32(12, h3, Endian.big)
      ..setUint32(16, h4, Endian.big);
    return out;
  }

  // ==================== SHA-256 ====================
  static const List<int> _k256 = [
    0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
    0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
    0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
    0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
    0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
    0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
    0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
    0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
  ];

  static Uint8List _sha256(Uint8List data) {
    int rotr(int v, int n) => ((v >>> n) | (v << (32 - n))) & 0xffffffff;

    final bitLen = data.length * 8;
    final padLen = ((data.length + 8) ~/ 64 + 1) * 64;
    final padded = Uint8List(padLen)..setRange(0, data.length, data);
    padded[data.length] = 0x80;
    final bd = ByteData.sublistView(padded)..setUint64(padLen - 8, bitLen, Endian.big);

    var h0 = 0x6a09e667, h1 = 0xbb67ae85, h2 = 0x3c6ef372, h3 = 0xa54ff53a;
    var h4 = 0x510e527f, h5 = 0x9b05688c, h6 = 0x1f83d9ab, h7 = 0x5be0cd19;

    final w = List<int>.filled(64, 0);
    for (var i = 0; i < padLen; i += 64) {
      for (var t = 0; t < 16; t++) {
        w[t] = bd.getUint32(i + t * 4, Endian.big);
      }
      for (var t = 16; t < 64; t++) {
        final s0 = rotr(w[t - 15], 7) ^ rotr(w[t - 15], 18) ^ (w[t - 15] >>> 3);
        final s1 = rotr(w[t - 2], 17) ^ rotr(w[t - 2], 19) ^ (w[t - 2] >>> 10);
        w[t] = (w[t - 16] + s0 + w[t - 7] + s1) & 0xffffffff;
      }

      var a = h0, b = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
      for (var t = 0; t < 64; t++) {
        final s1 = rotr(e, 6) ^ rotr(e, 11) ^ rotr(e, 25);
        final ch = (e & f) ^ ((~e & 0xffffffff) & g);
        final temp1 = (h + s1 + ch + _k256[t] + w[t]) & 0xffffffff;
        final s0 = rotr(a, 2) ^ rotr(a, 13) ^ rotr(a, 22);
        final maj = (a & b) ^ (a & c) ^ (b & c);
        final temp2 = (s0 + maj) & 0xffffffff;

        h = g;
        g = f;
        f = e;
        e = (d + temp1) & 0xffffffff;
        d = c;
        c = b;
        b = a;
        a = (temp1 + temp2) & 0xffffffff;
      }

      h0 = (h0 + a) & 0xffffffff;
      h1 = (h1 + b) & 0xffffffff;
      h2 = (h2 + c) & 0xffffffff;
      h3 = (h3 + d) & 0xffffffff;
      h4 = (h4 + e) & 0xffffffff;
      h5 = (h5 + f) & 0xffffffff;
      h6 = (h6 + g) & 0xffffffff;
      h7 = (h7 + h) & 0xffffffff;
    }

    final out = Uint8List(32);
    ByteData.sublistView(out)
      ..setUint32(0, h0, Endian.big)
      ..setUint32(4, h1, Endian.big)
      ..setUint32(8, h2, Endian.big)
      ..setUint32(12, h3, Endian.big)
      ..setUint32(16, h4, Endian.big)
      ..setUint32(20, h5, Endian.big)
      ..setUint32(24, h6, Endian.big)
      ..setUint32(28, h7, Endian.big);
    return out;
  }

  // ==================== SHA-512 ====================
  static const List<int> _k512 = [
    0x428a2f98d728ae22, 0x7137449123ef65cd, 0xb5c0fbcfec4d3b2f, 0xe9b5dba58189dbbc,
    0x3956c25bf348b538, 0x59f111f1b605d019, 0x923f82a4af194f9b, 0xab1c5ed5da6d8118,
    0xd807aa98a3030242, 0x12835b0145706fbe, 0x243185be4ee4b28c, 0x550c7dc3d5ffb4e2,
    0x72be5d74f27b896f, 0x80deb1fe3b1696b1, 0x9bdc06a725c71235, 0xc19bf174cf692694,
    0xe49b69c19ef14ad2, 0xefbe4786384f25e3, 0x0fc19dc68b8cd5b5, 0x240ca1cc77ac9c65,
    0x2de92c6f592b0275, 0x4a7484aa6ea6e483, 0x5cb0a9dcbd41fbd4, 0x76f988da831153b5,
    0x983e5152ee66dfab, 0xa831c66d2db43210, 0xb00327c898fb213f, 0xbf597fc7beef0ee4,
    0xc6e00bf33da88fc2, 0xd5a79147930aa725, 0x06ca6351e003826f, 0x142929670a0e6e70,
    0x27b70a8546d22ffc, 0x2e1b21385c26c926, 0x4d2c6dfc5ac42aed, 0x53380d139d95b3df,
    0x650a73548baf63de, 0x766a0abb3c77b2a8, 0x81c2c92e47edaee6, 0x92722c851482353b,
    0xa2bfe8a14cf10364, 0xa81a664bbc423001, 0xc24b8b70d0f89791, 0xc76c51a30654be30,
    0xd192e819d6ef5218, 0xd69906245565a910, 0xf40e35855771202a, 0x106aa07032bbd1b8,
    0x19a4c116b8d2d0c8, 0x1e376c085141ab53, 0x2748774cdf8eeb99, 0x34b0bcb5e19b48a8,
    0x391c0cb3c5c95a63, 0x4ed8aa4ae3418acb, 0x5b9cca4f7763e373, 0x682e6ff3d6b2b8a3,
    0x748f82ee5defb2fc, 0x78a5636f43172f60, 0x84c87814a1f0ab72, 0x8cc702081a6439ec,
    0x90befffa23631e28, 0xa4506cebde82bde9, 0xbef9a3f7b2c67915, 0xc67178f2e372532b,
    0xca273eceea26619c, 0xd186b8c721c0c207, 0xeada7dd6cde0eb1e, 0xf57d4f7fee6ed178,
    0x06f067aa72176fba, 0x0a637dc5a2c898a6, 0x113f9804bef90dae, 0x1b710b35131c471b,
    0x28db77f523047d84, 0x32caab7b40c72493, 0x3c9ebe0a15c9bebc, 0x431d67c49c100d4c,
    0x4cc5d4becb3e42b6, 0x597f299cfc657e2a, 0x5fcb6fab3ad6faec, 0x6c44198c4a475817,
  ];

  static Uint8List _sha512(Uint8List data) {
    int rotr(int v, int n) => (v >>> n) | (v << (64 - n));

    final bitLen = data.length * 8;
    final padLen = ((data.length + 16) ~/ 128 + 1) * 128;
    final padded = Uint8List(padLen)..setRange(0, data.length, data);
    padded[data.length] = 0x80;
    final bd = ByteData.sublistView(padded)..setUint64(padLen - 8, bitLen, Endian.big);

    var h0 = 0x6a09e667f3bcc908, h1 = 0xbb67ae8584caa73b;
    var h2 = 0x3c6ef372fe94f82b, h3 = 0xa54ff53a5f1d36f1;
    var h4 = 0x510e527fade682d1, h5 = 0x9b05688c2b3e6c1f;
    var h6 = 0x1f83d9abfb41bd6b, h7 = 0x5be0cd19137e2179;

    final w = List<int>.filled(80, 0);
    for (var i = 0; i < padLen; i += 128) {
      for (var t = 0; t < 16; t++) {
        w[t] = bd.getUint64(i + t * 8, Endian.big);
      }
      for (var t = 16; t < 80; t++) {
        final s0 = rotr(w[t - 15], 1) ^ rotr(w[t - 15], 8) ^ (w[t - 15] >>> 7);
        final s1 = rotr(w[t - 2], 19) ^ rotr(w[t - 2], 61) ^ (w[t - 2] >>> 6);
        w[t] = w[t - 16] + s0 + w[t - 7] + s1;
      }

      var a = h0, b = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
      for (var t = 0; t < 80; t++) {
        final s1 = rotr(e, 14) ^ rotr(e, 18) ^ rotr(e, 41);
        final ch = (e & f) ^ ((~e) & g);
        final temp1 = h + s1 + ch + _k512[t] + w[t];
        final s0 = rotr(a, 28) ^ rotr(a, 34) ^ rotr(a, 39);
        final maj = (a & b) ^ (a & c) ^ (b & c);
        final temp2 = s0 + maj;

        h = g;
        g = f;
        f = e;
        e = d + temp1;
        d = c;
        c = b;
        b = a;
        a = temp1 + temp2;
      }

      h0 += a;
      h1 += b;
      h2 += c;
      h3 += d;
      h4 += e;
      h5 += f;
      h6 += g;
      h7 += h;
    }

    final out = Uint8List(64);
    ByteData.sublistView(out)
      ..setUint64(0, h0, Endian.big)
      ..setUint64(8, h1, Endian.big)
      ..setUint64(16, h2, Endian.big)
      ..setUint64(24, h3, Endian.big)
      ..setUint64(32, h4, Endian.big)
      ..setUint64(40, h5, Endian.big)
      ..setUint64(48, h6, Endian.big)
      ..setUint64(56, h7, Endian.big);
    return out;
  }
}

