import React, { useState, useEffect, useCallback } from 'react';
import { StyleSheet, View, FlatList, RefreshControl, Platform, Dimensions } from 'react-native';
import { Provider as PaperProvider, Appbar, Card, Text, ActivityIndicator, Snackbar, MD3LightTheme, FAB, Portal, Modal, TextInput, Button, Menu } from 'react-native-paper';
import axios from 'axios';
import { CameraView, useCameraPermissions } from 'expo-camera';
import DateTimePicker from '@react-native-community/datetimepicker';

const API_URL = 'http://192.168.1.12:5175/api/Inventory';

export default function App() {
    const [inventory, setInventory] = useState([]);
    const [loading, setLoading] = useState(true);
    const [refreshing, setRefreshing] = useState(false);
    const [errorVisible, setErrorVisible] = useState(false);
    const [errorMessage, setErrorMessage] = useState('');

    const [showAddModal, setShowAddModal] = useState(false);
    const [barcode, setBarcode] = useState('');
    const [productName, setProductName] = useState('');
    const [quantity, setQuantity] = useState('');
    const [unit, setUnit] = useState('Litre');
    const [expirationDate, setExpirationDate] = useState(new Date());
    const [showDatePicker, setShowDatePicker] = useState(false);
    const [showUnitMenu, setShowUnitMenu] = useState(false);

    const [cameraVisible, setCameraVisible] = useState(false);
    const [permission, requestPermission] = useCameraPermissions();
    const [validationError, setValidationError] = useState('');

    const fetchInventory = useCallback(async () => {
        try {
            setErrorVisible(false);
            const response = await axios.get(API_URL);
            setInventory(response.data);
        } catch (error) {
            setErrorMessage('Could not connect to the backend server. Please pull down to try again.');
            setErrorVisible(true);
        } finally {
            setLoading(false);
            setRefreshing(false);
        }
    }, []);

    useEffect(() => {
        fetchInventory();
    }, [fetchInventory]);

    const onRefresh = useCallback(() => {
        setRefreshing(true);
        fetchInventory();
    }, [fetchInventory]);

    const openCamera = async () => {
        if (!permission?.granted) {
            const result = await requestPermission();
            if (!result.granted) {
                setValidationError('Camera permission is required to scan.');
                return;
            }
        }
        setCameraVisible(true);
    };

    const handleBarCodeScanned = ({ type, data }) => {
        setBarcode(data);
        setCameraVisible(false);
    };

    const handleAddStock = async () => {
        if (!productName.trim() || !quantity.trim()) {
            setValidationError('Product Name and Quantity are required.');
            return;
        }

        setShowAddModal(false);
        setBarcode('');
        setProductName('');
        setQuantity('');
        setUnit('Litre');
        setExpirationDate(new Date());
        setValidationError('');
    };

    const isExpiringSoon = (dateString) => {
        if (!dateString) return false;
        const expDate = new Date(dateString);
        const today = new Date();
        const diff = expDate - today;
        const diffDays = Math.ceil(diff / (1000 * 60 * 60 * 24));
        return diffDays <= 7 && diffDays >= 0;
    };

    const formatDate = (dateString) => {
        if (!dateString) return 'N/A';
        const date = new Date(dateString);
        return `${date.getDate().toString().padStart(2, '0')}.${(date.getMonth() + 1).toString().padStart(2, '0')}.${date.getFullYear()}`;
    };

    const renderItem = ({ item }) => {
        const isLowStock = item.totalQuantity < 20;
        const expiringSoon = isExpiringSoon(item.nearestExpirationDate);
        return (
            <Card style={styles.card} mode="elevated">
                <Card.Content>
                    <Text variant="titleLarge" style={styles.title}>{item.name}</Text>
                    <Text variant="bodyMedium" style={styles.subtitle}>Barcode: {item.barcode}</Text>
                    <View style={styles.row}>
                        <View style={styles.column}>
                            <Text variant="labelMedium" style={styles.label}>Total Quantity</Text>
                            <Text variant="headlineSmall" style={[styles.quantity, isLowStock && styles.redText]}>
                                {item.totalQuantity} {item.unit}
                            </Text>
                        </View>
                        <View style={styles.column}>
                            <Text variant="labelMedium" style={styles.label}>Nearest Expiration</Text>
                            <Text variant="titleMedium" style={[styles.date, expiringSoon && styles.alertBadge]}>
                                {formatDate(item.nearestExpirationDate)}
                            </Text>
                        </View>
                    </View>
                </Card.Content>
            </Card>
        );
    };

    return (
        <PaperProvider theme={MD3LightTheme}>
            <View style={styles.container}>
                <Appbar.Header elevated>
                    <Appbar.Content title="NutriStock Inventory" />
                </Appbar.Header>

                {loading ? (
                    <View style={styles.centerContent}>
                        <ActivityIndicator animating size="large" />
                    </View>
                ) : (
                    <FlatList
                        data={inventory}
                        keyExtractor={(item) => item.id.toString()}
                        renderItem={renderItem}
                        contentContainerStyle={styles.listContainer}
                        refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} colors={['#6200ee']} />}
                        ListEmptyComponent={!loading && !errorVisible && (<Text style={styles.emptyText}>No inventory found.</Text>)}
                    />
                )}

                <FAB style={styles.fab} icon="plus" onPress={() => setShowAddModal(true)} />

                <Portal>
                    <Modal visible={showAddModal} onDismiss={() => setShowAddModal(false)} contentContainerStyle={styles.modalContainer}>
                        {cameraVisible ? (
                            <View style={styles.cameraWrapper}>
                                <CameraView style={styles.camera} facing="back" onBarcodeScanned={handleBarCodeScanned} />
                                <Button mode="contained" onPress={() => setCameraVisible(false)} style={styles.cameraCloseBtn} buttonColor="#d32f2f">
                                    Cancel Scan
                                </Button>
                            </View>
                        ) : (
                            <View>
                                <Text variant="titleLarge" style={styles.modalTitle}>Add New Stock</Text>

                                <View style={styles.barcodeRow}>
                                    <TextInput label="Barcode" value={barcode} onChangeText={setBarcode} mode="outlined" style={styles.inputFlex} />
                                    <Button mode="contained" onPress={openCamera} style={styles.scanButton} icon="camera">Scan</Button>
                                </View>

                                <TextInput label="Product Name" value={productName} onChangeText={setProductName} mode="outlined" style={styles.input} />
                                <TextInput label="Quantity" value={quantity} onChangeText={setQuantity} mode="outlined" keyboardType="numeric" style={styles.input} />

                                <Menu
                                    visible={showUnitMenu}
                                    onDismiss={() => setShowUnitMenu(false)}
                                    anchor={<Button mode="outlined" onPress={() => setShowUnitMenu(true)} style={styles.unitButton}>{unit}</Button>}
                                >
                                    <Menu.Item onPress={() => { setUnit('Litre'); setShowUnitMenu(false); }} title="Litre" />
                                    <Menu.Item onPress={() => { setUnit('Kg'); setShowUnitMenu(false); }} title="Kg" />
                                    <Menu.Item onPress={() => { setUnit('Adet'); setShowUnitMenu(false); }} title="Adet" />
                                </Menu>

                                <View style={styles.datePickerRow}>
                                    <Button mode="outlined" onPress={() => setShowDatePicker(true)} style={styles.datePickerBtn}>
                                        {expirationDate ? formatDate(expirationDate.toISOString()) : 'Select Expiration'}
                                    </Button>
                                </View>

                                {showDatePicker && (
                                    <DateTimePicker
                                        value={expirationDate}
                                        mode="date"
                                        display={Platform.OS === 'ios' ? 'inline' : 'default'}
                                        onChange={(event, selected) => {
                                            setShowDatePicker(Platform.OS === 'android');
                                            if (selected) setExpirationDate(selected);
                                        }}
                                    />
                                )}

                                {validationError ? <Text style={styles.errorText}>{validationError}</Text> : null}
                                <Button mode="contained" onPress={handleAddStock} style={styles.submitBtn}>Save Stock</Button>
                            </View>
                        )}
                    </Modal>
                </Portal>

                <Snackbar visible={errorVisible} onDismiss={() => setErrorVisible(false)} action={{ label: 'Retry', onPress: fetchInventory }}>
                    {errorMessage}
                </Snackbar>
            </View>
        </PaperProvider>
    );
}

const styles = StyleSheet.create({
    container: { flex: 1, backgroundColor: '#f4f4f4' },
    centerContent: { flex: 1, justifyContent: 'center', alignItems: 'center' },
    listContainer: { padding: 16, paddingBottom: 80 },
    card: { marginBottom: 16, backgroundColor: '#ffffff' },
    title: { fontWeight: 'bold', marginBottom: 4 },
    subtitle: { color: '#666', marginBottom: 16 },
    row: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'flex-end' },
    column: { flex: 1 },
    label: { color: '#888', marginBottom: 4 },
    quantity: { fontWeight: 'bold' },
    date: { fontWeight: '600' },
    redText: { color: '#d32f2f' },
    alertBadge: { color: '#d32f2f', backgroundColor: '#ffebee', paddingHorizontal: 8, paddingVertical: 2, borderRadius: 6, overflow: 'hidden', alignSelf: 'flex-start', fontWeight: 'bold' },
    emptyText: { textAlign: 'center', marginTop: 40, color: '#888' },
    fab: { position: 'absolute', right: 16, bottom: 16, backgroundColor: '#6200ee' },
    modalContainer: { backgroundColor: 'white', margin: 20, borderRadius: 8, padding: 20 },
    modalTitle: { marginBottom: 12, textAlign: 'center', fontWeight: 'bold' },
    input: { marginBottom: 12 },
    inputFlex: { flex: 1, marginRight: 8 },
    scanButton: { justifyContent: 'center', marginTop: 6 },
    barcodeRow: { flexDirection: 'row', alignItems: 'center', marginBottom: 12 },
    unitButton: { marginBottom: 12, alignSelf: 'flex-start' },
    datePickerRow: { marginBottom: 12 },
    datePickerBtn: { alignSelf: 'flex-start' },
    submitBtn: { marginTop: 8, backgroundColor: '#6200ee' },
    errorText: { color: '#d32f2f', marginBottom: 8, textAlign: 'center' },
    cameraWrapper: { height: Dimensions.get('window').height * 0.5, borderRadius: 8, overflow: 'hidden', marginBottom: 12 },
    camera: { flex: 1 },
    cameraCloseBtn: { margin: 16 }
});