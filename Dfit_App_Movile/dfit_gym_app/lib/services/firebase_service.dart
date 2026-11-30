import 'package:cloud_firestore/cloud_firestore.dart';
import '../models/usuario.dart';
import '../models/rutina.dart';
import '../models/horario.dart';
import '../models/pago.dart';
import '../models/membresia.dart';
import '../utils/password_verifier.dart';

class LoginResult {
  final Usuario? user;
  final String? error;

  const LoginResult({this.user, this.error});
}

class FirebaseService {
  final FirebaseFirestore _db = FirebaseFirestore.instance;

  // Login: Busca por correo y verifica el hash PBKDF2 (ASP.NET Core Identity) o texto plano legado
  Future<LoginResult> login(String correo, String password) async {
    try {
      final correoNormalizado = correo.trim();
      var snapshot = await _db.collection('Usuarios')
          .where('Correo', isEqualTo: correoNormalizado)
          .get();

      if (snapshot.docs.isEmpty && correoNormalizado != correoNormalizado.toLowerCase()) {
        snapshot = await _db.collection('Usuarios')
            .where('Correo', isEqualTo: correoNormalizado.toLowerCase())
            .get();
      }

      if (snapshot.docs.isEmpty) {
        return const LoginResult(error: 'No existe una cuenta registrada con ese correo.');
      }

      var user = Usuario.fromFirestore(snapshot.docs.first);
      if (!user.activo) {
        return const LoginResult(error: 'Tu cuenta está desactivada. Contacta al administrador.');
      }

      if (!PasswordVerifier.verify(user.passwordHash, password)) {
        return const LoginResult(error: 'Contraseña incorrecta.');
      }

      return LoginResult(user: user);
    } catch (e) {
      print('Login error: $e');
      return LoginResult(error: 'Error al conectar con el servidor: $e');
    }
  }

  // Get User's Active Membership (verifica Activa == true y FechaFin > ahora)
  Stream<MembresiaUsuario?> getMembresiaActivaStream(String usuarioId) {
    return _db.collection('MembresiasUsuarios')
        .where('UsuarioId', isEqualTo: usuarioId)
        .where('Activa', isEqualTo: true)
        .snapshots()
        .asyncMap((snapshot) async {
          if (snapshot.docs.isEmpty) return null;

          final ahora = DateTime.now();
          final vigentes = snapshot.docs
              .map((doc) => MembresiaUsuario.fromFirestore(doc))
              .where((mu) => mu.fechaFin != null && mu.fechaFin!.isAfter(ahora))
              .toList();

          if (vigentes.isEmpty) return null;

          vigentes.sort((a, b) => b.fechaFin!.compareTo(a.fechaFin!));
          var mu = vigentes.first;

          // Join with Membresia details
          var mDoc = await _db.collection('Membresias').doc(mu.membresiaId).get();
          if (mDoc.exists) {
            mu.membresia = Membresia.fromFirestore(mDoc);
          }
          return mu;
        });
  }

  // Get Routines
  Stream<List<Rutina>> getRutinasStream() {
    return _db.collection('Rutinas')
        .where('Activa', isEqualTo: true)
        .snapshots()
        .map((snapshot) => snapshot.docs.map((doc) => Rutina.fromFirestore(doc)).toList());
  }

  // Get Schedules
  Stream<List<Horario>> getHorariosStream() {
    return _db.collection('Horarios')
        .snapshots()
        .map((snapshot) => snapshot.docs.map((doc) => Horario.fromFirestore(doc)).toList());
  }

  // Get Payments with Membership Names
  Stream<List<Pago>> getPagosStream(String usuarioId) {
    return _db.collection('Pagos')
        .where('UsuarioId', isEqualTo: usuarioId)
        .snapshots()
        .asyncMap((snapshot) async {
          List<Pago> pagos = [];
          for (var doc in snapshot.docs) {
            var pago = Pago.fromFirestore(doc);
            var mDoc = await _db.collection('Membresias').doc(pago.membresiaId).get();
            pago.membresiaNombre = mDoc.exists ? mDoc.get('Nombre') : 'N/A';
            pagos.add(pago);
          }
          return pagos;
        });
  }

  // Register Attendance (QR) - retorna null si tuvo éxito, o el mensaje de error exacto
  Future<String?> registrarAsistencia(String usuarioId, String qrToken) async {
    try {
      var muSnapshot = await _db.collection('MembresiasUsuarios')
          .where('UsuarioId', isEqualTo: usuarioId)
          .where('Activa', isEqualTo: true)
          .get();

      final ahora = DateTime.now();
      final tieneVigente = muSnapshot.docs.any((doc) {
        final mu = MembresiaUsuario.fromFirestore(doc);
        return mu.fechaFin != null && mu.fechaFin!.isAfter(ahora);
      });

      if (!tieneVigente) {
        return 'No tienes una membresía activa o vigente.';
      }

      await _db.collection('Asistencias').add({
        'UsuarioId': usuarioId,
        'FechaHoraEntrada': FieldValue.serverTimestamp(),
        'TokenUtilizado': qrToken,
      });
      return null;
    } catch (e) {
      print('Attendance error: $e');
      return 'Error al registrar asistencia: $e';
    }
  }

  // Get Attendance History for Calendar
  Stream<List<DateTime>> getAsistenciasStream(String usuarioId) {
    return _db.collection('Asistencias')
        .where('UsuarioId', isEqualTo: usuarioId)
        .snapshots()
        .map((snapshot) => snapshot.docs
            .map((doc) {
              final data = doc.data();
              final ts = data['FechaHoraEntrada'];
              return ts is Timestamp ? ts.toDate() : DateTime.now();
            })
            .toList());
  }
}
