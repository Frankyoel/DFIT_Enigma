import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart' show rootBundle;
import 'package:firebase_core/firebase_core.dart';
import 'package:provider/provider.dart';
import 'services/firebase_service.dart';
import 'models/usuario.dart';
import 'ui/screens/login_screen.dart';
import 'ui/screens/dashboard_screen.dart';

Future<FirebaseOptions> _loadFirebaseOptions() async {
  try {
    final jsonStr = await rootBundle.loadString('assets/google-services.json');
    final data = jsonDecode(jsonStr) as Map<String, dynamic>;
    final projectInfo = data['project_info'] as Map<String, dynamic>;
    final client = (data['client'] as List<dynamic>).first as Map<String, dynamic>;
    final clientInfo = client['client_info'] as Map<String, dynamic>;
    final apiKeys = client['api_key'] as List<dynamic>;

    return FirebaseOptions(
      apiKey: (apiKeys.first as Map<String, dynamic>)['current_key'] as String,
      appId: clientInfo['mobilesdk_app_id'] as String,
      messagingSenderId: projectInfo['project_number'] as String,
      projectId: projectInfo['project_id'] as String,
      storageBucket: projectInfo['storage_bucket'] as String?,
    );
  } catch (_) {
    return const FirebaseOptions(
      apiKey: String.fromEnvironment('FIREBASE_API_KEY', defaultValue: '00000000'),
      appId: '1:867453974083:android:a183a7eaeaceac2ad5c6f6',
      messagingSenderId: '867453974083',
      projectId: 'dfit-gym-cd550',
      storageBucket: 'dfit-gym-cd550.firebasestorage.app',
    );
  }
}

void main() async {
  WidgetsFlutterBinding.ensureInitialized();

  final firebaseOptions = await _loadFirebaseOptions();
  await Firebase.initializeApp(options: firebaseOptions);

  runApp(
    MultiProvider(
      providers: [
        Provider<FirebaseService>(create: (_) => FirebaseService()),
        ChangeNotifierProvider<AuthState>(create: (_) => AuthState()),
      ],
      child: const MyApp(),
    ),
  );
}

class AuthState with ChangeNotifier {
  Usuario? _currentUser;
  Usuario? get currentUser => _currentUser;

  void login(Usuario user) {
    _currentUser = user;
    notifyListeners();
  }

  void logout() {
    _currentUser = null;
    notifyListeners();
  }
}

class MyApp extends StatelessWidget {
  const MyApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'DFIT Power App',
      theme: ThemeData(
        colorScheme: ColorScheme.fromSeed(
          seedColor: const Color(0xFF1E88E5),
          brightness: Brightness.dark,
        ),
        useMaterial3: true,
      ),
      debugShowCheckedModeBanner: false,
      home: Consumer<AuthState>(
        builder: (context, auth, _) {
          return auth.currentUser == null
              ? const LoginScreen()
              : const DashboardScreen();
        },
      ),
    );
  }
}
